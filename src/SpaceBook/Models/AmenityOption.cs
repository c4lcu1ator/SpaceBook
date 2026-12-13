namespace SpaceBook.Models;

/// <summary>Строка списка удобств с флажком выбора (для окна помещения).</summary>
public sealed class AmenityOption
{
    public int AmenityId { get; init; }
    public string Name { get; init; } = "";
    public bool IsSelected { get; set; }
}
