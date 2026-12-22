using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using VirtoCommerce.ContentModule.Core.Exceptions;

namespace VirtoCommerce.ContentModule.Web.Filters;

/// <summary>
/// Answers a content path that cannot be resolved with one status on every content endpoint:
/// 404 for an unknown content type, 400 for an invalid store, theme or file path.
/// </summary>
public sealed class ContentPathExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not ContentPathException exception)
        {
            return;
        }

        var statusCode = exception is UnknownContentTypeException ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
        context.Result = new ObjectResult(new { exception.Message }) { StatusCode = statusCode };
        context.ExceptionHandled = true;
    }
}
