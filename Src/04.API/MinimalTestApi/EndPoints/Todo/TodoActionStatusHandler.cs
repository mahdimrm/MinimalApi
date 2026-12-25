using ApplicationService.Todo;
using Entities;
using LanguageExt;
using MinimalTest.Api.Tools;
using System.Net;

namespace MinimalTest.Api.EndPoints.Todo
{
    public static class TodoActionStatusHandler
    {
        public static IResult StatusHandler(this Either<ServiceStatus, TodoItem> result)
        {
            var response = result.Match(
                Left: status => status switch
                {
                    ServiceStatus.Failed => ApiResult.Failure(HttpStatusCode.InternalServerError, "Error Please Try Again Later", null),
                    ServiceStatus.NotFound => ApiResult.Failure(HttpStatusCode.NotFound, "Todo Was Not Found", ""),
                    _ => ApiResult.ApiException()
                },
                Right: todo => ApiResult.Success("The desired operation was completed successfully", todo));

            return Results.Json(response, statusCode: (int)response.StatusCode);
        }
    }
}
