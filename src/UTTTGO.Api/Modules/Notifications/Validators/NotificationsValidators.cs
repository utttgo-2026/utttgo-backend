using FluentValidation;
using Microsoft.Extensions.Options;
using UTTTGO.Api.Modules.Notifications.Application;

namespace UTTTGO.Api.Modules.Notifications.Validators;

public sealed class NotificationsQueryValidator : AbstractValidator<NotificationsQuery>
{
    public NotificationsQueryValidator(IOptions<NotificationOptions> options)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, options.Value.PageSizeMax);
    }
}

public sealed class MarkNotificationReadRequestValidator : AbstractValidator<MarkNotificationReadRequest>
{
    public MarkNotificationReadRequestValidator()
    {
        RuleFor(request => request.NotificationId)
            .NotEmpty()
            .Must(value => MongoDB.Bson.ObjectId.TryParse(value, out _))
            .WithMessage("El identificador de notificación no es válido.");
    }
}
