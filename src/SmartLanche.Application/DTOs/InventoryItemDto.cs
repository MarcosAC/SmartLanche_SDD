using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.DTOs;

public class InventoryItemDto
{
    public int Id { get; set; }
    public int? ProductId { get; set; }
    public string? ProductName { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal CurrentQuantity { get; set; }
    public decimal MinQuantity { get; set; }
    public decimal TotalReceivedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string UnitOfMeasure { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public bool IsLowStock { get; set; }
    public bool IsOutOfStock { get; set; }
    public decimal TotalValue { get; set; }

    // XAML-friendly property aliases (for backward compatibility with existing bindings)
    public string ProdutoNome => ProductName ?? string.Empty;
    public string Nome => Name;
    public decimal QuantidadeAtual => CurrentQuantity;
    public decimal QuantidadeMinima => MinQuantity;
    public decimal QuantidadeTotalRecebida => TotalReceivedQuantity;
    public decimal ValorUnitario => UnitPrice;
    public string UnidadeMedida => UnitOfMeasure;
    public bool EstoqueBaixo => IsLowStock;
    public bool EstoqueZerado => IsOutOfStock;
    public decimal ValorTotalEstoque => TotalValue;
    public string CategoryName => string.Empty; // Not available in DTO, would need join
    public StockStatus Status => IsOutOfStock ? StockStatus.OutOfStock : (IsLowStock ? StockStatus.Low : StockStatus.Normal);
}