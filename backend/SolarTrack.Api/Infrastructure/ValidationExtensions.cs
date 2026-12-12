using FluentValidation;

namespace SolarTrack.Api.Infrastructure;

public static class ValidationExtensions
{
    /// <summary>Runs a FluentValidation validator; invalid input becomes a 400 with per-field errors.</summary>
    public static async Task ValidateOrThrowAsync<T>(this IValidator<T> validator, T instance)
    {
        var result = await validator.ValidateAsync(instance);
        if (result.IsValid) return;

        var fields = result.Errors
            .Select(error => new FieldError(Naming.ToCamel(error.PropertyName), error.ErrorMessage))
            .ToList();
        throw new ApiException(400, "VALIDATION_FAILED", "Some fields are invalid.", fields);
    }
}
