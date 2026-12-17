using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Orders.Api.Catalog;
using Orders.Api.Data;
using Store.Testing;

namespace Orders.Tests;

// The real Orders API with a fake Catalog service.
public class OrdersApiFactory : ApiFactory<Program, OrdersDbContext>
{
    public FakeCatalog Catalog { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
            services.AddHttpClient<CatalogClient>().ConfigurePrimaryHttpMessageHandler(() => Catalog));
    }
}

// Answers the HTTP calls that would normally go to Catalog.
public class FakeCatalog : HttpMessageHandler
{
    public List<CatalogProduct> Products { get; } =
        [new(1, "Keyboard", 249.00m), new(2, "Mouse", 119.50m)];

    public Exception? Failure { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (Failure is not null) return Task.FromException<HttpResponseMessage>(Failure);

        var asked = request.RequestUri!.Query.TrimStart('?').Split('&')
            .Select(pair => int.Parse(pair.Replace("ids=", "")));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(Products.Where(p => asked.Contains(p.Id)))
        });
    }
}
