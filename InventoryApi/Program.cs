using Amazon;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.Model;
using InventoryApi;
using Microsoft.AspNetCore.Http.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JsonOptions>(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
});

var awsRegion = builder.Configuration["AWS:Region"] ?? "us-east-1";
var tableName = builder.Configuration["Inventory:TableName"] ?? "Inventory";

builder.Services.AddSingleton<IAmazonDynamoDB>(_ =>
{
    return new AmazonDynamoDBClient(RegionEndpoint.GetBySystemName(awsRegion));
});

builder.Services.AddSingleton<IDynamoDBContext, DynamoDBContext>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok("Inventory API is running"));

app.MapGet("/inventory/{storeId}/{sku}", async (
    string storeId, string sku, IDynamoDBContext context) =>
{
    var item = await context.LoadAsync<InventoryItem>(storeId, sku);
    return item is null
        ? Results.NotFound(new { message = "Item not found" })
        : Results.Ok(item);
});

app.MapPut("/inventory/put", async (InventoryItem request, IAmazonDynamoDB ddb) =>
{
    var put = new PutItemRequest
    {
        TableName = tableName,
        Item = new Dictionary<string, AttributeValue>
        {
            ["storeId"] = new AttributeValue(request.StoreId),
            ["sku"] = new AttributeValue(request.Sku),
            ["Name"] = new AttributeValue(request.Name),
            ["Quantity"] = new AttributeValue { N = request.Quantity.ToString() },
            ["Price"] = new AttributeValue { N = request.Price.ToString() }
        },
        // Uncomment to prevent overwriting existing items:
        // ConditionExpression = "attribute_not_exists(storeId) AND attribute_not_exists(sku)"
    };

    await ddb.PutItemAsync(put);
    return Results.Ok(new { message = "Item upserted with PutItem", request.StoreId, request.Sku });
});

app.MapPatch("/inventory/update", async (
    string storeId,
    string sku,
    int delta,
    bool requireNonNegative,
    IAmazonDynamoDB ddb) =>
{
    var request = new UpdateItemRequest
    {
        TableName = tableName,
        Key = new Dictionary<string, AttributeValue>
        {
            ["storeId"] = new AttributeValue(storeId),
            ["sku"] = new AttributeValue(sku)
        },
        UpdateExpression = "SET Quantity = Quantity + :delta",
        ExpressionAttributeValues = new Dictionary<string, AttributeValue>
        {
            [":delta"] = new AttributeValue { N = delta.ToString() },
            [":required"] = new AttributeValue { N = "0" }
        },
        ReturnValues = "ALL_NEW"
    };

    if (requireNonNegative && delta < 0)
    {
        request.ConditionExpression = "Quantity >= :required";
        request.ExpressionAttributeValues[":required"] = new AttributeValue
        {
            N = Math.Abs(delta).ToString()
        };
    }

    try
    {
        var response = await ddb.UpdateItemAsync(request);
        var newQuantity = int.Parse(response.Attributes["Quantity"].N);
        return Results.Ok(new { message = "Quantity updated", storeId, sku, newQuantity });
    }
    catch (ConditionalCheckFailedException)
    {
        return Results.BadRequest(new { message = "Update rejected: would result in negative quantity." });
    }
});
app.MapGet("/inventory/check/{storeId}/{sku}", async (
    string storeId, string sku, IAmazonDynamoDB ddb) =>
{
    var response = await ddb.GetItemAsync(new GetItemRequest
    {
        TableName = tableName,
        Key = new Dictionary<string, AttributeValue>
        {
            ["storeId"] = new AttributeValue(storeId),
            ["sku"] = new AttributeValue(sku)
        }
    });

    return response.Item.Count == 0
        ? Results.NotFound(new { message = "Item not found" })
        : Results.Ok(response.Item.ToDictionary(k => k.Key, v => v.Value));
});

app.Run();