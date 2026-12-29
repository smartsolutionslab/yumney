using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Recipes.Application.DTOs;
using SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests;

public class ImportStreamResponseTests
{
	private const string PageUrl = "https://example.com/recipe";
	private const int MaxResponseLength = 100_000;

	[Fact]
	public async Task ImportStreamAsync_Always_AnswersWithAnUncachedEventStream()
	{
		var response = await ImportAsync("""{"title":"Lasagne"}""");

		response.ContentType.Should().Be("text/event-stream");
		response.Headers.CacheControl.ToString().Should().Be("no-cache");
	}

	[Fact]
	public async Task ImportStreamAsync_CompletedField_IsSentBeforeTheResult()
	{
		var response = await ImportAsync("""{"title":"Lasagne"}""");

		var output = ReadBody(response);
		output.Should().Contain("event: field\ndata: {\"field\":\"title\",\"value\":\"Lasagne\"}\n\n");
		output.IndexOf("event: field", StringComparison.Ordinal).Should().BeLessThan(output.IndexOf("event: done", StringComparison.Ordinal));
	}

	[Fact]
	public async Task ImportStreamAsync_ResponseAtTheLimit_IsAccepted()
	{
		var response = await ImportAsync("{}", new string(' ', MaxResponseLength - 2));

		ReadBody(response).Should().EndWith("event: done\ndata: {}\n\n");
	}

	[Fact]
	public async Task ImportStreamAsync_ResponseBeyondTheLimit_EndsWithAFailure()
	{
		var response = await ImportAsync("{}", new string(' ', MaxResponseLength - 1));

		ReadBody(response).Should().EndWith("event: fail\ndata: Response too large\n\n");
	}

	private static async Task<HttpResponse> ImportAsync(params string[] modelOutput)
	{
		var content = new ScrapedContent("content", RecipeUrl.From(PageUrl));
		var scraper = Substitute.For<IWebScraper>();
		scraper.ScrapeAsync(Arg.Any<RecipeUrl>(), Arg.Any<CancellationToken>()).Returns(content);
		var extraction = Substitute.For<IRecipeExtractionService>();
		extraction.StreamExtractAsync(content, Arg.Any<CancellationToken>()).Returns(modelOutput.ToAsyncEnumerable());
		var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

		await RecipesEndpoints.ImportStreamAsync(context, PageUrl, scraper, extraction, NullLogger<Program>.Instance, CancellationToken.None);

		return context.Response;
	}

	private static string ReadBody(HttpResponse response) => Encoding.UTF8.GetString(((MemoryStream)response.Body).ToArray());
}
