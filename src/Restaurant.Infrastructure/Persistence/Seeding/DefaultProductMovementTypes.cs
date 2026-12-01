namespace Restaurant.Infrastructure.Persistence.Seeding;

public sealed record DefaultProductMovementTypeDefinition(
    string Name,
    string? Description,
    bool IsInput);

public static class DefaultProductMovementTypes
{
    /// <summary>
    /// Defaults for ProductUnits mode. Production stays on ProductProductionDocuments — not listed here.
    /// </summary>
    public static readonly DefaultProductMovementTypeDefinition[] All =
    [
        new("Ingreso por regalo / donación", "Stock recibido sin compra ni producción", IsInput: true),
        new("Ajuste positivo", "Corrección por conteo físico (más stock)", IsInput: true),
        new("Donación / regalo entregado", "Salida sin venta (donación o regalo)", IsInput: false),
        new("Consumo interno", "Uso interno del local sin venta", IsInput: false),
        new("Salida por baja", "Descarte intencional de producto", IsInput: false),
        new("Salida por pérdida", "Merma o deterioro no planificado", IsInput: false),
        new("Ajuste negativo", "Corrección por conteo físico (menos stock)", IsInput: false),
    ];
}
