using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClutterStock.Api.Tests.Infrastructure;
using ClutterStock.Contracts.Items;
using ClutterStock.Entities;
using ClutterStock.Infrastructure.Database;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ItemStatus = ClutterStock.Contracts.Items.ItemStatus;

namespace ClutterStock.Api.Tests.Items;

/// <summary>Items inside other items, and the fields that came with them (status, quantity, attributes).</summary>
public sealed class ItemContainmentTests : IClassFixture<ClutterStockApiFactory>, IAsyncLifetime
{
    private const string ItemsRoute = "/api/v1/items";

    private readonly ClutterStockApiFactory _factory;

    public ItemContainmentTests(ClutterStockApiFactory factory) => _factory = factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Post_InsideAnItem_IsEffectivelyInThatItemsRoom()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        var shelf = await CreateInRoomAsync(client, garage, "Shelf");
        var box = await CreateInItemAsync(client, shelf.Id, "Box");

        var module = await CreateInItemAsync(client, box.Id, "Memory module");

        Assert.Null(module.RoomId);
        Assert.Equal(box.Id, module.ParentItemId);
        Assert.Equal(garage, module.EffectiveRoomId);
        Assert.Equal(garage, shelf.RoomId);
        Assert.Null(shelf.ParentItemId);
        Assert.Equal(garage, shelf.EffectiveRoomId);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(null, null)]
    public async Task Post_BothOrNeitherPlacement_Returns400(int? roomId, int? parentItemId)
    {
        var response = await CreateClient(_factory)
            .PostAsJsonAsync(ItemsRoute, new AddItemRequest(roomId, "Box", null, null, null, parentItemId), Ct);

        Assert.Equal(["ParentItemId", "RoomId"], await ReadErrorKeysAsync(response));
    }

    [Fact]
    public async Task Put_BothPlacements_Returns400()
    {
        var response = await CreateClient(_factory)
            .PutAsJsonAsync($"{ItemsRoute}/1", new UpdateItemRequest(1, "Box", null, null, null, 1), Ct);

        Assert.Equal(["ParentItemId", "RoomId"], await ReadErrorKeysAsync(response));
    }

    [Fact]
    public async Task UnknownParent_Returns400()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        var box = await CreateInRoomAsync(client, garage, "Box");

        var post = await client.PostAsJsonAsync(ItemsRoute, new AddItemRequest(null, "Cable", null, null, null, 9999), Ct);
        var put = await MoveIntoAsync(client, box, 9999);

        Assert.Equal(["ParentItemId"], await ReadErrorKeysAsync(post));
        Assert.Equal(["ParentItemId"], await ReadErrorKeysAsync(put));
    }

    [Fact]
    public async Task Put_MovingAContainer_MovesItsContents()
    {
        var client = CreateClient(_factory);
        var (garage, office) = await SeedRoomsAsync();
        var shelf = await CreateInRoomAsync(client, garage, "Shelf");
        var box = await CreateInItemAsync(client, shelf.Id, "Box");
        var module = await CreateInItemAsync(client, box.Id, "Memory module");

        var response = await client.PutAsJsonAsync($"{ItemsRoute}/{shelf.Id}", new UpdateItemRequest(office, "Shelf", null, null, null), Ct);
        response.EnsureSuccessStatusCode();

        Assert.Equal(office, (await GetItemAsync(client, module.Id)).EffectiveRoomId);
        Assert.Equal(office, Assert.Single(await GetItemsAsync(client, $"{ItemsRoute}/{box.Id}/contents")).EffectiveRoomId);
        Assert.All(await GetItemsAsync(client, ItemsRoute), item => Assert.Equal(office, item.EffectiveRoomId));
    }

    [Fact]
    public async Task Put_RoomIdOnANestedItem_TakesItOut()
    {
        var client = CreateClient(_factory);
        var (garage, office) = await SeedRoomsAsync();
        var box = await CreateInRoomAsync(client, garage, "Box");
        var cable = await CreateInItemAsync(client, box.Id, "Cable");

        var response = await client.PutAsJsonAsync($"{ItemsRoute}/{cable.Id}", new UpdateItemRequest(office, "Cable", null, null, null), Ct);
        response.EnsureSuccessStatusCode();

        var moved = await GetItemAsync(client, cable.Id);
        Assert.Equal(office, moved.RoomId);
        Assert.Null(moved.ParentItemId);
        Assert.Equal(office, moved.EffectiveRoomId);
    }

    [Fact]
    public async Task Put_IntoItselfOrItsOwnContents_Returns400AndChangesNothing()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        var shelf = await CreateInRoomAsync(client, garage, "Shelf");
        var box = await CreateInItemAsync(client, shelf.Id, "Box");
        var tray = await CreateInItemAsync(client, box.Id, "Tray");

        foreach (var parent in new[] {shelf, box, tray})
            Assert.Equal(["ParentItemId"], await ReadErrorKeysAsync(await MoveIntoAsync(client, shelf, parent.Id)));

        Assert.Equal(garage, (await GetItemAsync(client, shelf.Id)).RoomId);
    }

    [Fact]
    public async Task Put_ConcurrentMovesThatWouldFormACycle_OnlyOneSucceeds()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();

        for (var round = 0; round < 20; round++)
        {
            var left = await CreateInRoomAsync(client, garage, "Left");
            var right = await CreateInRoomAsync(client, garage, "Right");

            var responses = await Task.WhenAll(MoveIntoAsync(client, left, right.Id), MoveIntoAsync(client, right, left.Id));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], responses.Select(static r => r.StatusCode).Order());
        }

        // Reading the list resolves every item's room, so it would not finish on a cycle.
        Assert.Equal(40, (await GetItemsAsync(client, ItemsRoute)).Count);
    }

    [Fact]
    public async Task Get_Contents_ReturnsOnlyWhatIsDirectlyInside()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        var shelf = await CreateInRoomAsync(client, garage, "Shelf");
        var box = await CreateInItemAsync(client, shelf.Id, "Box");
        var lamp = await CreateInItemAsync(client, shelf.Id, "Lamp");
        await CreateInItemAsync(client, box.Id, "Cable");

        Assert.Equal([box.Id, lamp.Id], (await GetItemsAsync(client, $"{ItemsRoute}/{shelf.Id}/contents")).Select(static i => i.Id));
        Assert.Empty(await GetItemsAsync(client, $"{ItemsRoute}/{lamp.Id}/contents"));

        var unknown = await client.GetAsync($"{ItemsRoute}/9999/contents", Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Delete_ItemWithContents_Returns409UntilItIsEmpty()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        var box = await CreateInRoomAsync(client, garage, "Box");
        var cable = await CreateInItemAsync(client, box.Id, "Cable");

        await AssertConflictAsync(await client.DeleteAsync($"{ItemsRoute}/{box.Id}", Ct));
        Assert.Equal(2, (await GetItemsAsync(client, ItemsRoute)).Count);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{ItemsRoute}/{cable.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{ItemsRoute}/{box.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Delete_ItemFilledJustBeforeTheSave_Returns409()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        var box = await CreateInRoomAsync(client, garage, "Box");

        using var racing = _factory.WithWebHostBuilder(static builder => builder.ConfigureTestServices(static services =>
                                                           services.ConfigureDbContext<ApplicationContext>(static options =>
                                                               options.AddInterceptors(new FillItemBeforeDeleteInterceptor()))));

        await AssertConflictAsync(await CreateClient(racing).DeleteAsync($"{ItemsRoute}/{box.Id}", Ct));
        Assert.Equal(2, (await GetItemsAsync(client, ItemsRoute)).Count);
    }

    [Fact]
    public async Task Delete_RoomOrLocation_KeepsEverythingWhenAnItemHasContents()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        var lamp = await CreateInRoomAsync(client, garage, "Lamp");
        var box = await CreateInRoomAsync(client, garage, "Box");
        var cable = await CreateInItemAsync(client, box.Id, "Cable");

        await AssertConflictAsync(await client.DeleteAsync($"/api/v1/rooms/{garage}", Ct));
        await AssertConflictAsync(await client.DeleteAsync("/api/v1/locations/1", Ct));

        Assert.Equal([lamp.Id, box.Id, cable.Id], (await GetItemsAsync(client, ItemsRoute)).Select(static i => i.Id));
    }

    [Fact]
    public async Task Delete_RoomWithoutNestedItems_StillDeletesItsItems()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();
        await CreateInRoomAsync(client, garage, "Lamp");

        var response = await client.DeleteAsync($"/api/v1/rooms/{garage}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await GetItemsAsync(client, ItemsRoute));
    }

    [Fact]
    public async Task StatusQuantityAndAttributes_AreStoredAndReplaced()
    {
        var client = CreateClient(_factory);
        var (garage, _) = await SeedRoomsAsync();

        var post = await client.PostAsJsonAsync(ItemsRoute,
                                                new AddItemRequest(garage, "CPU", null, null, null, null, ItemStatus.Stored, 3,
                                                                   new Dictionary<string, string> {["socket"] = "AM4", ["cores"] = "8"}),
                                                Ct);

        post.EnsureSuccessStatusCode();
        Assert.Contains("\"status\":\"Stored\"", await post.Content.ReadAsStringAsync(Ct));
        var created = await GetItemAsync(client, 1);
        Assert.Equal(ItemStatus.Stored, created.Status);
        Assert.Equal(3, created.Quantity);
        Assert.Equal(new Dictionary<string, string> {["socket"] = "AM4", ["cores"] = "8"}, created.Attributes);

        var put = await client.PutAsJsonAsync($"{ItemsRoute}/1",
                                              new UpdateItemRequest(null, "CPU", null, null, null, null, ItemStatus.Disposed, 2,
                                                                    new Dictionary<string, string> {["socket"] = "AM5"}),
                                              Ct);

        put.EnsureSuccessStatusCode();
        var updated = await GetItemAsync(client, 1);
        Assert.Equal(ItemStatus.Disposed, updated.Status);
        Assert.Equal(2, updated.Quantity);
        Assert.Equal(new Dictionary<string, string> {["socket"] = "AM5"}, updated.Attributes);
    }

    [Fact]
    public async Task ClientThatSendsOnlyTheOldFields_GetsDefaultsAndKeepsTheNewOnes()
    {
        var client = CreateClient(_factory);
        var (garage, office) = await SeedRoomsAsync();

        var post = await SendJsonAsync(client, HttpMethod.Post, ItemsRoute, $$"""{"roomId":{{garage}},"name":"Box"}""");
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var box = await GetItemAsync(client, 1);
        Assert.Equal(ItemStatus.InUse, box.Status);
        Assert.Equal(1, box.Quantity);
        Assert.Empty(box.Attributes);

        var attributes = new Dictionary<string, string> {["length"] = "2 m"};
        await client.PostAsJsonAsync(ItemsRoute, new AddItemRequest(null, "Cable", null, null, null, box.Id, ItemStatus.Stored, 4, attributes), Ct);

        // What the web UI sends for a nested item: it has no room of its own to send.
        var put = await SendJsonAsync(client, HttpMethod.Put, $"{ItemsRoute}/2", """{"name":"Long cable","notes":"grey"}""");
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var cable = await GetItemAsync(client, 2);
        Assert.Equal("Long cable", cable.Name);
        Assert.Equal(box.Id, cable.ParentItemId);
        Assert.Equal(ItemStatus.Stored, cable.Status);
        Assert.Equal(4, cable.Quantity);
        Assert.Equal(attributes, cable.Attributes);

        var move = await SendJsonAsync(client, HttpMethod.Put, $"{ItemsRoute}/1", $$"""{"roomId":{{office}},"name":"Box"}""");
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        Assert.Equal(office, (await GetItemAsync(client, 1)).RoomId);
    }

    [Theory]
    [InlineData("\"quantity\":0", "Quantity")]
    [InlineData("\"quantity\":-1", "Quantity")]
    [InlineData("\"status\":7", "Status")]
    [InlineData("\"attributes\":{\" \":\"x\"}", "Attributes")]
    [InlineData("\"attributes\":{\"socket\":null}", "Attributes")]
    [InlineData("\"attributes\":{\"socket\":\"a\\u0000b\"}", "Attributes")]
    public async Task Post_InvalidField_Returns400(string field, string expectedKey)
    {
        var response = await SendJsonAsync(CreateClient(_factory), HttpMethod.Post, ItemsRoute, $$"""{"roomId":1,"name":"Box",{{field}}}""");

        Assert.Equal([expectedKey], await ReadErrorKeysAsync(response));
    }

    [Fact]
    public async Task Post_UnknownStatusName_Returns400()
    {
        var response = await SendJsonAsync(CreateClient(_factory), HttpMethod.Post, ItemsRoute, """{"roomId":1,"name":"Box","status":"Lost"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(51, 1, 1)]
    [InlineData(1, 101, 1)]
    [InlineData(1, 1, 501)]
    public async Task Post_AttributesOverALimit_Returns400(int count, int nameLength, int valueLength)
    {
        var attributes = Enumerable.Range(0, count)
                                   .ToDictionary(i => i.ToString().PadLeft(nameLength, 'n'), _ => new string('v', valueLength));

        var response = await CreateClient(_factory)
            .PostAsJsonAsync(ItemsRoute, new AddItemRequest(1, "Box", null, null, null, Attributes: attributes), Ct);

        Assert.Equal(["Attributes"], await ReadErrorKeysAsync(response));
    }

    [Fact]
    public async Task SwaggerDocument_DescribesContainment()
    {
        var response = await _factory.CreateClient().GetAsync("/swagger/v1/swagger.json", Ct);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var paths = document.RootElement.GetProperty("paths");
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.True(paths.TryGetProperty("/api/v1/items/{id}/contents", out _));
        foreach (var route in new[] {"/api/v1/items/{id}", "/api/v1/rooms/{id}", "/api/v1/locations/{id}"})
        {
            var conflict = paths.GetProperty(route).GetProperty("delete").GetProperty("responses").GetProperty("409");
            Assert.True(conflict.GetProperty("content").TryGetProperty("application/problem+json", out _));
        }

        Assert.Equal("""{"enum":["InUse","Stored","Disposed"],"type":"string","description":"What is happening with an item."}""",
                     JsonSerializer.Serialize(schemas.GetProperty("ClutterStock.Contracts.Items.ItemStatus")));

        Assert.Equal("""{"type":"object","additionalProperties":{"type":"string"},"description":"Free-form string pairs, e.g. socket=AM4.","nullable":true}""",
                     JsonSerializer.Serialize(schemas.GetProperty("ClutterStock.Contracts.Items.ItemResponse").GetProperty("properties").GetProperty("attributes")));

        Assert.Equal("""{"$ref":"#/components/schemas/ClutterStock.Contracts.Items.ItemStatus"}""",
                     JsonSerializer.Serialize(schemas.GetProperty("ClutterStock.Contracts.Items.UpdateItemRequest").GetProperty("properties").GetProperty("status")));
    }

    private static HttpClient CreateClient(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);
        return client;
    }

    private async Task<(int Garage, int Office)> SeedRoomsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationContext>();
        var now = DateTimeOffset.UtcNow;
        var location = new Location {Name = "Home", CreatedAtUtc = now};
        db.Locations.Add(location);
        await db.SaveChangesAsync(Ct);

        var garage = new Room {LocationId = location.Id, Name = "Garage", CreatedAtUtc = now};
        var office = new Room {LocationId = location.Id, Name = "Office", CreatedAtUtc = now};
        db.Rooms.AddRange(garage, office);
        await db.SaveChangesAsync(Ct);

        return (garage.Id, office.Id);
    }

    private static Task<ItemResponse> CreateInRoomAsync(HttpClient client, int roomId, string name) =>
        CreateAsync(client, new AddItemRequest(roomId, name, null, null, null));

    private static Task<ItemResponse> CreateInItemAsync(HttpClient client, int parentItemId, string name) =>
        CreateAsync(client, new AddItemRequest(null, name, null, null, null, parentItemId));

    private static async Task<ItemResponse> CreateAsync(HttpClient client, AddItemRequest request)
    {
        var response = await client.PostAsJsonAsync(ItemsRoute, request, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ItemResponse>(Ct))!;
    }

    private static Task<HttpResponseMessage> MoveIntoAsync(HttpClient client, ItemResponse item, int parentItemId) =>
        client.PutAsJsonAsync($"{ItemsRoute}/{item.Id}", new UpdateItemRequest(null, item.Name, null, null, null, parentItemId), Ct);

    private static async Task<ItemResponse> GetItemAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync<ItemResponse>($"{ItemsRoute}/{id}", Ct))!;

    private static async Task<IReadOnlyList<ItemResponse>> GetItemsAsync(HttpClient client, string route) =>
        (await client.GetFromJsonAsync<IReadOnlyList<ItemResponse>>(route, Ct))!;

    private static async Task<HttpResponseMessage> SendJsonAsync(HttpClient client, HttpMethod method, string route, string json)
    {
        using var request = new HttpRequestMessage(method, route);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.SendAsync(request, Ct);
    }

    private static async Task<IEnumerable<string>> ReadErrorKeysAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return problem.RootElement.GetProperty("errors")
                      .EnumerateObject()
                      .Select(static error => error.Name)
                      .Order(StringComparer.Ordinal)
                      .ToList();
    }

    private static async Task AssertConflictAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Contains("has other items inside", problem.RootElement.GetProperty("detail").GetString());
        Assert.True(problem.RootElement.TryGetProperty("requestId", out _));
    }

    /// <summary>Puts something inside every item that is about to be deleted, just before EF Core deletes it.</summary>
    private sealed class FillItemBeforeDeleteInterceptor : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
                                                                                    InterceptionResult<int> result,
                                                                                    CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            foreach (var entry in context.ChangeTracker.Entries<Item>()
                                         .Where(static e => e.State is EntityState.Deleted))
            {
                await context.Database.ExecuteSqlAsync($"""INSERT INTO "Item" ("ParentItemId", "Name", "CreatedAtUtc") VALUES ({entry.Entity.Id}, 'Late arrival', now())""",
                                                       cancellationToken);
            }

            return result;
        }
    }
}
