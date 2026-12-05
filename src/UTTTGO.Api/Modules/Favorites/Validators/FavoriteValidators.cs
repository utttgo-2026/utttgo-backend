using FluentValidation;
using Microsoft.Extensions.Options;
using UTTTGO.Api.Modules.Favorites.Application;

namespace UTTTGO.Api.Modules.Favorites.Validators;

public sealed class FavoritesQueryValidator : AbstractValidator<FavoritesQuery>
{
    public FavoritesQueryValidator(IOptions<FavoriteOptions> options)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, options.Value.PageSizeMax);
    }
}

public sealed class FavoriteProductIdValidator : AbstractValidator<string>
{
    public FavoriteProductIdValidator()
    {
        RuleFor(productId => productId)
            .NotEmpty()
            .Must(productId => MongoDB.Bson.ObjectId.TryParse(productId, out _));
    }
}
