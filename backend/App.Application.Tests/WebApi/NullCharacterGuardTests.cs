using System.Text.Json;
using App.Contracts.Requests.Users;
using App.WebApi.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace App.Application.Tests.WebApi;

public class NullCharacterGuardTests
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new NullCharacterStringConverter() }
    };

    [Fact]
    public void Converter_WhenStringContainsNul_ShouldThrowJsonException()
    {
        const string json = """{"firstName":"a\u0000b","lastName":"x"}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UpdateUserRequest>(json, Options));
    }

    [Fact]
    public void Converter_WhenStringsAreNormal_ShouldDeserialize()
    {
        const string json = """{"firstName":"Ștefan","lastName":"O'Neil","phoneNumber":null}""";

        var request = JsonSerializer.Deserialize<UpdateUserRequest>(json, Options);

        Assert.Equal("Ștefan", request!.FirstName);
        Assert.Null(request.PhoneNumber);
    }

    [Theory]
    [InlineData("?SearchTerm=a%00b")]
    [InlineData("?City=%00")]
    [InlineData("?a%00=1")]
    public async Task Middleware_WhenQueryContainsNul_ShouldReturn400(string query)
    {
        var nextCalled = false;
        var middleware = new NullCharacterQueryMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/adverts";
        context.Request.QueryString = new QueryString(query);
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task Middleware_WhenQueryIsNormal_ShouldCallNext()
    {
        var nextCalled = false;
        var middleware = new NullCharacterQueryMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/adverts";
        context.Request.QueryString = new QueryString("?SearchTerm=Chi%C8%99in%C4%83u&City=Chisinau");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }
}
