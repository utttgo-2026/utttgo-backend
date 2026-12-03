using FluentValidation;
using UTTTGO.Api.Modules.Catalog.Contracts;

namespace UTTTGO.Api.Modules.Catalog.Validators;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).Cascade(CascadeMode.Stop).NotEmpty()
            .Must(x => x!.Trim().Length is >= 1 and <= 100);
        RuleFor(x => x.SortOrder).NotNull().GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).Must((x, value) => !x.HasName || value is not null && value.Trim().Length is >= 1 and <= 100);
        RuleFor(x => x.SortOrder).Must((x, value) => !x.HasSortOrder || value >= 0);
    }
}
