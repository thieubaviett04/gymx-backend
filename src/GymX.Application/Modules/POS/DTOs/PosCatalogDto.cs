namespace GymX.Application.Modules.POS.DTOs;

public class PosCatalogItemDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class PosCatalogCategoryDto
{
    public string Category { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<PosCatalogItemDto> Items { get; set; } = [];
}

public class PosCatalogDto
{
    public List<PosCatalogCategoryDto> Categories { get; set; } = [];
    public List<PosCatalogItemDto> Items { get; set; } = [];
}
