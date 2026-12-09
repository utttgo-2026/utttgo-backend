using UTTTGO.Api.Shared.Moderation;

namespace UTTTGO.Api.Modules.Catalog.Application;

// Field names match the public JSON contract so the client can highlight the exact input.
public static class ProductModerationInputs
{
    public static List<ModerationInput> From(string? name, string? description, IEnumerable<string>? ingredients)
    {
        var inputs = new List<ModerationInput>();
        if (name is not null) inputs.Add(new("name", name));
        if (description is not null) inputs.Add(new("description", description));
        if (ingredients is not null)
        {
            var index = 0;
            foreach (var ingredient in ingredients)
                inputs.Add(new($"ingredients[{index++}]", ingredient));
        }

        return inputs;
    }
}
