namespace SmartLanche.Domain.Entities;

public class Combo : IEntity
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<ComboItem> ComboItems { get; set; } = new List<ComboItem>();

    public bool IsAvailable => ComboItems.All(ci => ci.Product?.IsActive == true);

    public IEnumerable<(Product Product, int Quantity)> GetComponents()
    {
        return ComboItems
            .Where(ci => ci.Product != null)
            .Select(ci => (ci.Product!, ci.Quantity));
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new ArgumentException("Combo name is required");
        }

        if (Price <= 0)
        {
            throw new ArgumentException("Combo price must be greater than zero");
        }

        if (ComboItems.Count < 2)
        {
            throw new ArgumentException("Combo must have at least 2 component items");
        }

        foreach (var item in ComboItems)
        {
            if (item.Product == null)
            {
                throw new ArgumentException("All combo items must reference a valid product");
            }

            if (item.Quantity <= 0)
            {
                throw new ArgumentException("Quantity of each item must be greater than zero");
            }
        }
    }
}