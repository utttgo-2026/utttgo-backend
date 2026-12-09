using UTTTGO.Api.Shared.Moderation;

namespace UTTTGO.Api.Modules.Sellers.Application;

// Field names are the public contract names of the seller endpoints (storeName, description).
// Phone is a contact number, not free text, so it is not moderated.
public static class SellerModerationInputs
{
    public static List<ModerationInput> From(string? storeName, string? description)
    {
        var inputs = new List<ModerationInput>();
        if (storeName is not null) inputs.Add(new("storeName", storeName));
        if (description is not null) inputs.Add(new("description", description));
        return inputs;
    }
}
