using System.Text;
using System.Threading.RateLimiting;
using System.Security.Claims;
using Dapper;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Repositories;
using SolarTrack.Api.Services;

// Dapper: map user_id (SQL) to UserId (C#), and DATE / TIME columns to DateOnly / TimeOnly.
DapperSetup.Register();

var builder = WebApplication.CreateBuilder(args);

// Local settings (connection string, JWT key) live in a file that is NOT committed to Git.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// ---------- Settings ----------
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key is missing or too short. Copy appsettings.Example.json to appsettings.Local.json " +
        "and set Jwt:Key to a random text of at least 32 characters.");
}

builder.Services.Configure<AppOptions>(builder.Configuration.GetSection("App"));

// ---------- Dependency injection (controllers -> services -> repositories -> MySQL) ----------
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IFileStore, FileStore>();
builder.Services.AddSingleton<IImageProcessor, ImageProcessor>();
builder.Services.AddSingleton<IDbConnectionFactory, DbConnectionFactory>();
builder.Services.AddSingleton<IPasswordService, PasswordService>();
builder.Services.AddSingleton<ITokenService, TokenService>();

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IHealthRepository, HealthRepository>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ISiteRepository, SiteRepository>();
builder.Services.AddScoped<IJobTypeRepository, JobTypeRepository>();
builder.Services.AddScoped<IJobRepository, JobRepository>();
builder.Services.AddScoped<IDutyRepository, DutyRepository>();
builder.Services.AddScoped<IReportRepository, ReportRepository>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IStaffService, StaffService>();
builder.Services.AddScoped<IHealthService, HealthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<ISiteService, SiteService>();
builder.Services.AddScoped<IReferenceService, ReferenceService>();
builder.Services.AddScoped<IJobService, JobService>();
builder.Services.AddScoped<IDutyService, DutyService>();
builder.Services.AddScoped<ILocationService, LocationService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddHostedService<MaintenanceService>();
builder.Services.AddScoped<DevSeeder>();

builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

// ---------- Controllers, with one error shape for invalid input ----------
builder.Services.AddControllers()
.AddJsonOptions(options =>
{
    // "09:00" and "09:00:00" are both accepted for times.
    options.JsonSerializerOptions.Converters.Add(new LenientTimeOnlyConverter());
})
.ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var fields = context.ModelState
            .Where(entry => entry.Value != null && entry.Value.Errors.Count > 0)
            .SelectMany(entry => entry.Value!.Errors.Select(error =>
                new FieldError(Naming.ToCamel(entry.Key), string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Invalid value." : error.ErrorMessage)))
            .ToList();
        var body = new ApiErrorResponse(400, "VALIDATION_FAILED", "Some fields are invalid.", fields,
            ErrorWriter.CorrelationIdOf(context.HttpContext));
        return new BadRequestObjectResult(body);
    };
});

// ---------- Authentication: JWT bearer, re-checked against the database on every request ----------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
            RoleClaimType = "role"
        };

        options.Events = new JwtBearerEvents
        {
            // On every request: the user must still be active, the password stamp must still match
            // (a password reset invalidates old tokens), and the role is read from the database.
            OnTokenValidated = async context =>
            {
                var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                var idText = context.Principal?.FindFirst("sub")?.Value;
                var stamp = context.Principal?.FindFirst("pwd")?.Value;

                if (!int.TryParse(idText, out var userId))
                {
                    context.Fail("Invalid token.");
                    return;
                }

                var user = await users.GetByIdAsync(userId);
                if (user == null || !user.IsActive || stamp != TokenService.StampOf(user.PasswordHash))
                {
                    context.Fail("Token is no longer valid.");
                    return;
                }

                var identity = new ClaimsIdentity(
                    new[]
                    {
                        new Claim("sub", user.Id.ToString()),
                        new Claim("name", user.Name),
                        new Claim("email", user.Email),
                        new Claim("role", user.Role)
                    },
                    JwtBearerDefaults.AuthenticationScheme, "name", "role");
                context.Principal = new ClaimsPrincipal(identity);
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                await ErrorWriter.WriteAsync(context.HttpContext, 401, "UNAUTHORIZED",
                    "You are not signed in, or your session has expired. Please sign in again.");
            },
            OnForbidden = async context =>
            {
                await ErrorWriter.WriteAsync(context.HttpContext, 403, "FORBIDDEN",
                    "You do not have permission to do this.");
            }
        };
    });
builder.Services.AddAuthorization();

// ---------- Rate limit on login (per client address) ----------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        await ErrorWriter.WriteAsync(context.HttpContext, 429, "TOO_MANY_REQUESTS",
            "Too many sign-in attempts. Please wait a minute and try again.");
    };
});

// ---------- CORS for the Angular dev server ----------
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
              ?? new[] { "http://localhost:4200" };
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

// ---------- Swagger ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "SolarTrack API", Version = "v1" });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "SolarTrack.Api.xml"));
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Sign in with POST /api/auth/login, then paste the token here."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ---------- Pipeline (order matters) ----------
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "SolarTrack API v1"));

app.UseCors();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapControllers();

// Development only: give the demo users from seed.sql a real password hash.
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    try
    {
        await scope.ServiceProvider.GetRequiredService<DevSeeder>().RunAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Development seeding was skipped (is MySQL running and is the connection string correct?).");
    }
}

app.Run();
