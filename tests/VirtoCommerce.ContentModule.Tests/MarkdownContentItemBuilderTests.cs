using System.Linq;
using VirtoCommerce.ContentModule.Core.Model;
using VirtoCommerce.ContentModule.Data.Search;
using Xunit;

namespace VirtoCommerce.ContentModule.Tests;

public class MarkdownContentItemBuilderTests
{
    private const string StoreId = "TestStore";

    [Fact]
    public void BuildIndexDocument_FrontMatter_IndexesMetadata()
    {
        // Arrange
        var builder = new MarkdownContentItemBuilder();
        var file = CreateFile("---\ntitle: Hello\npermalink: about\ntags: [a, b]\n---\nBody text");

        // Act
        var document = builder.BuildIndexDocument(StoreId, "pages", file);

        // Assert
        Assert.Contains(document.Fields, x => x.Name == "title" && x.Values.Contains("Hello"));
        Assert.Contains(document.Fields, x => x.Name == "permalink" && x.Values.Contains("/about"));
        Assert.Contains(document.Fields, x => x.Name == "tags__0" && x.Values.Contains("a"));
        Assert.Contains(document.Fields, x => x.Name == "tags__1" && x.Values.Contains("b"));
    }

    // CVE-2026-142212: a self-referencing anchored sequence used as a mapping key
    // crashed the whole process with StackOverflowException in YamlDotNet < 18.1.2.
    [Fact]
    public void BuildIndexDocument_SelfReferencingYamlKey_DoesNotCrash()
    {
        // Arrange
        var builder = new MarkdownContentItemBuilder();
        var file = CreateFile("---\n? &a [*a]\n: value\ntitle: Hello\n---\nBody text");

        // Act
        var document = builder.BuildIndexDocument(StoreId, "pages", file);

        // Assert
        Assert.Contains(document.Fields, x => x.Name == "title" && x.Values.Contains("Hello"));
    }

    private static IndexableContentFile CreateFile(string content)
    {
        return new IndexableContentFile
        {
            Name = "page.md",
            RelativeUrl = "/pages/page.md",
            ParentUrl = "/pages",
            ContentType = "pages",
            StoreId = StoreId,
            Content = content,
        };
    }
}
