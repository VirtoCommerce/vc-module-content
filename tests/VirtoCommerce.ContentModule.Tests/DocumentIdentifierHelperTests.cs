using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Data.Search;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

[Trait("Category", "Unit")]
public sealed class DocumentIdentifierHelperTests
{
    [Fact]
    public void ParseId_WithNonAsciiUrl_ReturnsTheSameUrl()
    {
        var id = DocumentIdentifierHelper.GenerateId("Store1", "pages", new ContentFile { RelativeUrl = "/й.md" });

        var result = DocumentIdentifierHelper.ParseId(id);

        Assert.Equal(("Store1", "pages", "/й.md"), result);
    }
}
