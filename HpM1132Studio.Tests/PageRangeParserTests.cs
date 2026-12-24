using HpM1132Studio.Core.Services;
using Xunit;

namespace HpM1132Studio.Tests;

public class PageRangeParserTests
{
    [Theory]
    [InlineData("", 5, new[] { 1, 2, 3, 4, 5 })]
    [InlineData("all", 3, new[] { 1, 2, 3 })]
    [InlineData("1-3, 5", 6, new[] { 1, 2, 3, 5 })]
    [InlineData("4-2, 1", 5, new[] { 4, 3, 2, 1 })]
    public void Parse_ValidRanges_ReturnsExpectedPages(string input, int total, int[] expected)
    {
        var result = PageRangeParser.Parse(input, total);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("0", 5)]
    [InlineData("1-6", 5)]
    [InlineData("abc", 5)]
    public void Parse_InvalidRanges_Throws(string input, int total)
    {
        Assert.ThrowsAny<Exception>(() => PageRangeParser.Parse(input, total));
    }
}
