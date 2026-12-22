using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using VirtoCommerce.ContentModule.Core.Exceptions;
using VirtoCommerce.ContentModule.Web.Controllers.Api;
using VirtoCommerce.ContentModule.Web.Filters;
using VirtoCommerce.Platform.Core.Exceptions;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

/// <summary>
/// Every content endpoint answers a content path that cannot be resolved with the same 4xx, never 500.
/// </summary>
[Trait("Category", "Unit")]
public class ContentPathExceptionFilterTests
{
    [Fact]
    public void UnknownContentType_IsNotFound()
    {
        var context = Handle(new UnknownContentTypeException("unknown"));

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.True(context.ExceptionHandled);
    }

    [Fact]
    public void InvalidContentPath_IsBadRequest()
    {
        var context = Handle(new ContentPathException("Invalid storeId '..'."));

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(context.Result).StatusCode);
    }

    [Theory]
    [MemberData(nameof(OtherExceptions))]
    public void OtherExceptions_AreLeftAlone(Exception exception)
    {
        var context = Handle(exception);

        Assert.Null(context.Result);
        Assert.False(context.ExceptionHandled);
    }

    public static IEnumerable<object[]> OtherExceptions() =>
    [
        [new PlatformException("File extension is not allowed.")],
        [new InvalidOperationException("other")],
    ];

    [Fact]
    public void ContentController_UsesTheFilter()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(ContentController), typeof(ContentPathExceptionFilterAttribute)));
    }

    private static ExceptionContext Handle(Exception exception)
    {
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var context = new ExceptionContext(actionContext, []) { Exception = exception };

        new ContentPathExceptionFilterAttribute().OnException(context);

        return context;
    }
}
