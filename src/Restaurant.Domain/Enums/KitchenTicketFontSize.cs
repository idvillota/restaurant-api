namespace Restaurant.Domain.Enums;

/// <summary>Relative type size for kitchen comanda PDFs.</summary>
public enum KitchenTicketFontSize
{
    Normal = 0,
    Large = 1,
}

public static class KitchenTicketFont
{
    public static KitchenTicketFontSize Normalize(int raw) =>
        raw == (int)KitchenTicketFontSize.Large
            ? KitchenTicketFontSize.Large
            : KitchenTicketFontSize.Normal;

    /// <summary>Multiplier applied to base comanda font sizes.</summary>
    public static float Scale(KitchenTicketFontSize size) =>
        size == KitchenTicketFontSize.Large ? 1.35f : 1f;
}
