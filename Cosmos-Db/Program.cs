using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Azure.Cosmos;
using SendGrid;
using Microsoft.Extensions.Configuration;


var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureAppConfiguration(config =>
    {
        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);

        config.AddEnvironmentVariables();

    })
    .ConfigureServices((context, services) =>
    {
        var config = context.Configuration;

        var account = config["CosmosDb:Account"];
        var key = config["CosmosDb:Key"];
        var databaseName = config["CosmosDb:DatabaseName"];
        var containerName = config["CosmosDb:ContainerName"];


        Console.WriteLine($"Account: {account}");
        Console.WriteLine($"Key: {key}");
        Console.WriteLine($"Database: {databaseName}");
        Console.WriteLine($"Container: {containerName}");

        var cosmosClient = new CosmosClient(account, key);
        var container = cosmosClient.GetDatabase(databaseName).GetContainer(containerName);

        services.AddSingleton(container);
        services.AddSingleton(new SendGridClient(config["CustomerAPIKey"]));
    })
    .Build();

await host.RunAsync();
