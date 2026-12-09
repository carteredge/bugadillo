using Microsoft.AspNetCore.Components.Web;

namespace Bugadillo.UI.Tests;

public sealed class TablePickerTests : UiTestContext
{
    private readonly List<TableSize> picked = [];
    private int cancellations;

    private IRenderedComponent<TablePicker> RenderPicker(int size = 4) =>
        Render<TablePicker>(parameters => parameters
            .Add(picker => picker.Size, size)
            .Add(picker => picker.OnPick, size => picked.Add(size))
            .Add(picker => picker.OnCancel, () => cancellations++));

    private static void Press(IRenderedComponent<TablePicker> picker, params string[] keys)
    {
        foreach (var key in keys)
        {
            picker.Find(".table-picker").KeyDown(new KeyboardEventArgs { Key = key });
        }
    }

    [Fact]
    public void ShowsASquareGridAndStartsAtOneByOne()
    {
        var picker = RenderPicker(size: 4);

        Assert.Equal(16, picker.FindAll(".table-picker-cell").Count);
        Assert.Single(picker.FindAll(".table-picker-cell.selected"));
        Assert.Equal("1 × 1", picker.Find(".table-picker-label").TextContent);
    }

    [Fact]
    public void ArrowKeys_ChangeTheSizeWithinTheGrid()
    {
        var picker = RenderPicker(size: 3);

        Press(picker, "ArrowRight", "ArrowRight", "ArrowRight", "ArrowDown", "ArrowLeft", "ArrowUp", "ArrowUp", "ArrowDown");

        Assert.Equal("2 × 2", picker.Find(".table-picker-label").TextContent);
        Assert.Equal(4, picker.FindAll(".table-picker-cell.selected").Count);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void EnterOrSpace_PicksTheSize(string key)
    {
        var picker = RenderPicker();

        Press(picker, "ArrowDown", "ArrowRight", key);

        Assert.Equal([new TableSize(2, 2)], picked);
    }

    [Theory]
    [InlineData("Escape")]
    [InlineData("Tab")]
    public void EscapeOrTab_Cancels(string key)
    {
        Press(RenderPicker(), key);

        Assert.Equal(1, cancellations);
        Assert.Empty(picked);
    }

    [Fact]
    public void OtherKeys_DoNothing()
    {
        var picker = RenderPicker();

        Press(picker, "a");

        Assert.Equal("1 × 1", picker.Find(".table-picker-label").TextContent);
    }

    [Fact]
    public void Pointer_HighlightsAndPicks()
    {
        var picker = RenderPicker(size: 4);

        picker.FindAll(".table-picker-cell")[4 * 2 + 1].MouseEnter();
        Assert.Equal("3 × 2", picker.Find(".table-picker-label").TextContent);

        picker.FindAll(".table-picker-cell")[4 * 2 + 1].Click();
        Assert.Equal([new TableSize(3, 2)], picked);
    }

    [Fact]
    public void ClickingOutside_Cancels()
    {
        RenderPicker().Find(".table-picker-backdrop").Click();

        Assert.Equal(1, cancellations);
    }

    [Fact]
    public void TakesFocusWhenItOpens()
    {
        RenderPicker();

        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "Blazor._internal.domWrapper.focus");
    }
}
