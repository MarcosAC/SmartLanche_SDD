using System.Collections.ObjectModel;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;
using SmartLanche.Presentation.Commands;
using SmartLanche.Presentation.Services;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;

namespace SmartLanche.Presentation.ViewModels.Inventory;

public sealed class InventoryListViewModel : ScopedViewModelBase
{
    private readonly IToastNotificationService _toastService;

    private StockStatus? _filterStatus;
    private string _statusText = string.Empty;
    private decimal _totalInventoryValue;
    private int _totalItemsCount;
    private string _searchText = string.Empty;
    private string? _sortColumn;
    private bool _sortDescending;

    public event EventHandler<InventoryItemDto>? RequestAddStock;
    public event EventHandler<InventoryItemDto>? RequestRemoveStock;
    public event EventHandler<InventoryItemDto>? RequestViewHistory;
    public event EventHandler<InventoryItemDto>? RequestEditMinStock;

    public ICommand AddStockCommand { get; }
    public ICommand RemoveStockCommand { get; }
    public ICommand ViewHistoryCommand { get; }
    public ICommand EditMinStockCommand { get; }
    public ICommand RefreshCommand { get; }

    public ObservableCollection<InventoryItemDto> Items { get; } = [];

    public StockStatus? FilterStatus
    {
        get => _filterStatus;
        set
        {
            if (SetProperty(ref _filterStatus, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public string? SortColumn
    {
        get => _sortColumn;
        set
        {
            if (SetProperty(ref _sortColumn, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public bool SortDescending
    {
        get => _sortDescending;
        set
        {
            if (SetProperty(ref _sortDescending, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public decimal TotalInventoryValue
    {
        get => _totalInventoryValue;
        private set => SetProperty(ref _totalInventoryValue, value);
    }

    public int TotalItemsCount
    {
        get => _totalItemsCount;
        private set => SetProperty(ref _totalItemsCount, value);
    }

    public string TotalInventoryValueFormatted => TotalInventoryValue.ToString("C2", new System.Globalization.CultureInfo("pt-BR"));

    public InventoryListViewModel(
        IServiceScopeFactory scopeFactory,
        IToastNotificationService toastService)
        : base(scopeFactory)
    {
        _toastService = toastService ?? throw new ArgumentNullException(nameof(toastService));

        AddStockCommand = new RelayCommand<InventoryItemDto>(OnAddStock);
        RemoveStockCommand = new RelayCommand<InventoryItemDto>(OnRemoveStock);
        ViewHistoryCommand = new RelayCommand<InventoryItemDto>(OnViewHistory);
        EditMinStockCommand = new RelayCommand<InventoryItemDto>(OnEditMinStock);
        RefreshCommand = new RelayCommand(async _ => await LoadAsync());
    }

    public async Task LoadAsync()
    {
        if (IsLoading)
            return;

        await ExecuteWithLoadingInScopeAsync(async (scope, ct) =>
        {
            var repository = scope.ServiceProvider.GetRequiredService<IInventoryRepository>();
            var items = await repository.GetAllAsync(null, null, ct);
            var dtos = items.Select(MapToDto).ToList();

            // Apply search filter (client-side)
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var searchTerm = SearchText.ToLowerInvariant();
                dtos = ApplySearchFilter(dtos, searchTerm).ToList();
            }
            else if (FilterStatus.HasValue)
            {
                dtos = ApplySearchFilter(dtos, string.Empty).ToList();
            }

            // Apply sorting
            dtos = ApplySort(dtos).ToList();

            Items.Clear();
            foreach (var item in dtos)
            {
                Items.Add(item);
            }

            StatusText = $"{Items.Count} itens em estoque";
            TotalItemsCount = Items.Count;
            TotalInventoryValue = Items.Sum(i => i.TotalValue);
        });
    }

    
    private static InventoryItemDto MapToDto(InventoryItem item)
    {
        return new InventoryItemDto
        {
            Id = item.Id,
            ProductId = item.ProductId,
            ProductName = item.Product?.Name,
            Name = item.Name,
            CurrentQuantity = item.CurrentQuantity,
            MinQuantity = item.MinQuantity,
            TotalReceivedQuantity = item.TotalReceivedQuantity,
            UnitPrice = item.UnitPrice,
            UnitOfMeasure = item.UnitOfMeasure,
            Notes = item.Notes,
            IsLowStock = item.IsLowStock,
            IsOutOfStock = item.IsOutOfStock,
            TotalValue = item.TotalValue
        };
    }

    private IReadOnlyList<InventoryItemDto> ApplySearchFilter(IReadOnlyList<InventoryItemDto> items, string searchTerm)
    {
        var filtered = items.Where(i =>
            i.Id.ToString().Contains(searchTerm) ||
            i.ProdutoNome?.ToLowerInvariant().Contains(searchTerm) == true ||
            i.Nome?.ToLowerInvariant().Contains(searchTerm) == true ||
            i.UnidadeMedida?.ToLowerInvariant().Contains(searchTerm) == true);

        if (FilterStatus.HasValue)
        {
            filtered = filtered.Where(i => i.Status == FilterStatus.Value);
        }

        return filtered.ToList();
    }

    private IReadOnlyList<InventoryItemDto> ApplySort(IReadOnlyList<InventoryItemDto> items)
    {
        if (string.IsNullOrWhiteSpace(SortColumn))
        {
            return items
                .OrderByDescending(i => i.Status)
                .ThenBy(i => i.ProdutoNome)
                .ToList();
        }

        var sorted = SortColumn.ToLowerInvariant() switch
        {
            "id" => items.OrderBy(i => i.Id),
            "produto" or "produtonome" => items.OrderBy(i => i.ProdutoNome),
            "nome" => items.OrderBy(i => i.Nome),
            "quantidadeatual" or "quantidade" or "estoque" => items.OrderBy(i => i.QuantidadeAtual),
            "quantidademinima" or "minimo" => items.OrderBy(i => i.QuantidadeMinima),
            "valorunitario" or "valor" => items.OrderBy(i => i.ValorUnitario),
            "valortotalestoque" or "valortotal" => items.OrderBy(i => i.ValorTotalEstoque),
            "unidademedida" or "unidade" => items.OrderBy(i => i.UnidadeMedida),
            "estoquebaixo" or "baixo" => items.OrderByDescending(i => i.EstoqueBaixo),
            "estoquezerado" or "zerado" => items.OrderByDescending(i => i.EstoqueZerado),
            _ => items.OrderBy(i => i.ProdutoNome)
        };

        return SortDescending ? sorted.Reverse().ToList() : sorted.ToList();
    }

    private void OnAddStock(InventoryItemDto? item)
    {
        if (item is not null)
            RequestAddStock?.Invoke(this, item);
    }

    private void OnRemoveStock(InventoryItemDto? item)
    {
        if (item is not null)
            RequestRemoveStock?.Invoke(this, item);
    }

    private void OnViewHistory(InventoryItemDto? item)
    {
        if (item is not null)
            RequestViewHistory?.Invoke(this, item);
    }

    private void OnEditMinStock(InventoryItemDto? item)
    {
        if (item is not null)
            RequestEditMinStock?.Invoke(this, item);
    }
}