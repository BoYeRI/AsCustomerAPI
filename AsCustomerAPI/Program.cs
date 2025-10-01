using CustomerModels;
using Microsoft.Azure.Cosmos;
using Microsoft.OpenApi.Models;


var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;


var cosmosClient = new CosmosClient(config["CosmosDb:Account"], config["CosmosDb:Key"]);
builder.Services.AddSingleton(cosmosClient);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Customer API", Version = "v1" });
});

var app = builder.Build();

app.MapPost("/customers", async (Customer customer, CosmosClient client, IConfiguration config) =>
{
    var customerContainer = client.GetContainer(config["CosmosDb:DatabaseName"], "customers");

    if (customer.SalesRepresentative == null || string.IsNullOrWhiteSpace(customer.SalesRepresentative.Name))
    {
        return Results.BadRequest("Ansvarig säljare måste anges med minst namn.");
    }

    if (string.IsNullOrWhiteSpace(customer.id))
    {
        customer.id = Guid.NewGuid().ToString();
    }

    await customerContainer.CreateItemAsync(customer, new PartitionKey(customer.id));

    return Results.Ok("Kunden har lagts till.");

});

app.MapPut("/customers/{id}", async (string id, Customer customer, CosmosClient client, IConfiguration config) =>
{
    var container = client.GetContainer(config["CosmosDb:DatabaseName"], "customers");

    customer.id = id;

    await container.UpsertItemAsync(customer, new PartitionKey(id));

    return Results.Ok("Kunden har uppdaterats.");
});


app.MapDelete("/customers/{id}", async (string id, CosmosClient client, IConfiguration config) =>
{
    var container = client.GetContainer(config["CosmosDb:DatabaseName"], "customers");

    try
    {
        await container.DeleteItemAsync<Customer>(id, new PartitionKey(id));
        return Results.Ok("Kunden har tagits bort");
    }
    catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
    {
        return Results.NotFound($"Customer with ID '{id}' was not found.");
    }
});


app.MapGet("/customers/search", async (string? customerName, string? salesRepName, CosmosClient client, IConfiguration config) =>
{
    var container = client.GetContainer(config["CosmosDb:DatabaseName"], "customers");


    var queryText = "SELECT * FROM c WHERE 1=1";

    if (!string.IsNullOrWhiteSpace(customerName))
    {
        queryText += " AND CONTAINS(c.name, @customerName)";
    }

    if (!string.IsNullOrWhiteSpace(salesRepName))
    {
        queryText += " AND CONTAINS(c.salesRepresentative.name, @salesRepName)";
    }

    var queryDef = new QueryDefinition(queryText);

    if (!string.IsNullOrWhiteSpace(customerName))
    {
        queryDef.WithParameter("@customerName", customerName);
    }

    if (!string.IsNullOrWhiteSpace(salesRepName))
    {
        queryDef.WithParameter("@salesRepName", salesRepName);
    }

    var results = new List<Customer>();
    var iterator = container.GetItemQueryIterator<Customer>(queryDef);

    while (iterator.HasMoreResults)
    {
        var response = await iterator.ReadNextAsync();
        results.AddRange(response.Resource);
    }

    return Results.Ok("Detta är en av våra nya kund och den säljare" +
        "som specifikt har hand om han/hon.");
});



app.UseSwagger();
app.UseSwaggerUI();
app.MapGet("/", () => "API is running ✅");
app.Run();