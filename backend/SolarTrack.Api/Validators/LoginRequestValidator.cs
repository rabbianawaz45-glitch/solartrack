using FluentValidation;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Enter your email.")
            .EmailAddress().WithMessage("Enter a valid email address.")
            .MaximumLength(255);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Enter your password.")
            .MaximumLength(200);
    }
}
