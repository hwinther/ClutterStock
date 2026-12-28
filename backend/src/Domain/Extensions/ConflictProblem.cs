using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace ClutterStock.Domain.Extensions;

/// <summary>
///     409 with a problem-details body. <c>TypedResults.Problem</c> does not describe its status code to
///     OpenAPI, and <c>TypedResults.Conflict</c> skips the problem-details enrichment.
/// </summary>
public sealed class ConflictProblem(string title, string detail) : IResult, IEndpointMetadataProvider
{
    public static void PopulateMetadata(MethodInfo method, EndpointBuilder builder) =>
        builder.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status409Conflict, typeof(ProblemDetails), ["application/problem+json"]));

    public Task ExecuteAsync(HttpContext httpContext) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: title, detail: detail)
                    .ExecuteAsync(httpContext);
}
