using FluentValidation;

public class CreateBookingValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingValidator()
    {
        RuleFor(x => x.ServiceId).GreaterThan(0);
        RuleFor(x => x.CustomerName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.CustomerPhone).Matches(CustomerContact.PhonePattern);
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.StartUtc).Must(d => VietnamTime.NormalizeUtc(d) > DateTime.UtcNow)
            .WithMessage("Thời gian đặt phải ở tương lai");
        RuleFor(x => x.TurnstileToken)
            .MaximumLength(2048);
    }
}
