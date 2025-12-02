using Amazon.DynamoDBv2.DataModel;

namespace InventoryApi;

[DynamoDBTable("Inventory")]
public class InventoryItem
{
    [DynamoDBHashKey("storeId")]
    public string StoreId { get; set; } = default!;

    [DynamoDBRangeKey("sku")]
    public string Sku { get; set; } = default!;

    [DynamoDBProperty("Name")]
    public string Name { get; set; } = default!;

    [DynamoDBProperty("Quantity")]
    public int Quantity { get; set; }

    [DynamoDBProperty("Price")]
    public decimal Price { get; set; }
}