using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Dialogs;

public sealed class DialogServiceTests
{
    private static readonly DialogRequest Question = new("Title", "Message", [new("yes", "Yes", IsDefault: true), new("no", "No")]);

    [Fact]
    public async Task ShowAsync_WaitsForTheChoice()
    {
        var dialogs = new DialogService();
        var changes = 0;
        dialogs.Changed += () => changes++;

        var answer = dialogs.ShowAsync(Question);
        Assert.Same(Question, dialogs.Current);
        Assert.False(answer.IsCompleted);

        dialogs.Complete("no");

        Assert.Equal("no", (await answer)!.Choice);
        Assert.Null(dialogs.Current);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task AnAnswerGivenAsTheDialogOpens_StillReachesTheCaller()
    {
        var dialogs = new DialogService();
        dialogs.Changed += () =>
        {
            if (dialogs.Current is not null)
            {
                dialogs.Complete("no");
            }
        };

        Assert.Equal("no", (await dialogs.ShowAsync(Question))!.Choice);
    }

    [Fact]
    public async Task Cancel_AnswersNull()
    {
        var dialogs = new DialogService();
        var answer = dialogs.ShowAsync(Question);

        dialogs.Cancel();

        Assert.Null(await answer);
    }

    [Fact]
    public async Task ShowAsync_WhileAnotherIsOpen_CancelsTheFirst()
    {
        var dialogs = new DialogService();
        var first = dialogs.ShowAsync(Question);

        var second = dialogs.ShowAsync(Question);
        dialogs.Complete("yes");

        Assert.Null(await first);
        Assert.Equal("yes", (await second)!.Choice);
    }

    [Fact]
    public void Complete_WithNoDialog_DoesNothing()
    {
        var dialogs = new DialogService();

        dialogs.Complete("yes");

        Assert.Null(dialogs.Current);
    }

    [Fact]
    public async Task Complete_ClampsNumberFieldsAndFillsMissingOnes()
    {
        var dialogs = new DialogService();
        var answer = dialogs.ShowAsync(EditingDialogs.InsertTable(sizeLimit: 10));

        dialogs.Complete("insert", new Dictionary<string, int> { [EditingDialogs.Rows] = 50 });

        Assert.Equal((10, 3), EditingDialogs.ToTableSize(await answer));
    }

    [Fact]
    public void CustomSort_OffersEveryLevelOfTheList()
    {
        var field = Assert.Single(EditingDialogs.CustomSort(levelCount: 3).NumberFields);

        Assert.Equal((EditingDialogs.Levels, 3, 1, 3), (field.Id, field.Value, field.Minimum, field.Maximum));
        Assert.Equal(["Sort A-Z", "Sort Z-A", "Cancel"], EditingDialogs.CustomSort(3).Choices.Select(choice => choice.Label));
    }

    [Theory]
    [InlineData("ascending", false)]
    [InlineData("descending", true)]
    public void ToCustomSort_GivesTheLevelsAndDirection(string choice, bool descending) =>
        Assert.Equal((2, descending), EditingDialogs.ToCustomSort(new DialogResult(choice, new Dictionary<string, int> { [EditingDialogs.Levels] = 2 })));

    [Fact]
    public void SortBlocks_OffersOnlyThePresentKinds_ListsAndQuotesChecked()
    {
        var request = EditingDialogs.SortBlocks(SortContents.All);

        Assert.Equal(["List Items", "Table Rows", "Code Contents", "Blockquote Contents"], request.CheckboxFields.Select(checkbox => checkbox.Label));
        Assert.Equal([true, false, false, true], request.CheckboxFields.Select(checkbox => checkbox.IsChecked));
        Assert.Equal(["Sort Blocks in Place", "Sort Blocks by First Line"], request.Choices.Select(choice => choice.Label));
        Assert.Null(request.Message);
        Assert.Equal(DialogLayout.Links, request.Layout);
        Assert.Equal(["Code Contents"], EditingDialogs.SortBlocks(SortContents.Code).CheckboxFields.Select(checkbox => checkbox.Label));
    }

    [Fact]
    public async Task ToBlockSort_TakesTheArrangementAndCheckedContents()
    {
        var dialogs = new DialogService();
        var answer = dialogs.ShowAsync(EditingDialogs.SortBlocks(SortContents.ListItems | SortContents.Code));
        dialogs.Complete("byFirstLine", checks: new Dictionary<string, bool> { ["code"] = true });

        var options = EditingDialogs.ToBlockSort(await answer, new SortOptions(Descending: true, Levels: 2));

        Assert.Equal(new SortOptions(true, 2, BlockArrangement.ByFirstLine, SortContents.ListItems | SortContents.Code), options);
    }

    [Fact]
    public void ToBlockSort_InPlaceWithNothingChecked_SortsOnlyParagraphs() =>
        Assert.Equal(
            new SortOptions(false, null, BlockArrangement.InPlace, SortContents.None),
            EditingDialogs.ToBlockSort(new DialogResult("inPlace", new Dictionary<string, int>()), new SortOptions(false)));

    [Fact]
    public void ToBlockSort_Cancelled_IsNull()
    {
        Assert.Null(EditingDialogs.ToBlockSort(null, new SortOptions(false)));
        Assert.Null(EditingDialogs.ToBlockSort(new DialogResult("cancel", new Dictionary<string, int>()), new SortOptions(false)));
    }

    [Fact]
    public void ToCustomSort_Cancelled_IsNull()
    {
        Assert.Null(EditingDialogs.ToCustomSort(null));
        Assert.Null(EditingDialogs.ToCustomSort(new DialogResult("cancel", new Dictionary<string, int>())));
    }

    [Fact]
    public void ToTableSize_Cancelled_IsNull()
    {
        Assert.Null(EditingDialogs.ToTableSize(null));
        Assert.Null(EditingDialogs.ToTableSize(new DialogResult("cancel", new Dictionary<string, int>())));
    }

    [Theory]
    [InlineData("keep", FootnoteClearing.Keep)]
    [InlineData("remove", FootnoteClearing.RemoveReferences)]
    [InlineData("inline", FootnoteClearing.InlineText)]
    [InlineData("cancel", null)]
    public void ToFootnoteClearing_MapsEachChoice(string choice, FootnoteClearing? expected) =>
        Assert.Equal(expected, EditingDialogs.ToFootnoteClearing(new DialogResult(choice, new Dictionary<string, int>())));

    [Fact]
    public void ToFootnoteClearing_Cancelled_IsNull() =>
        Assert.Null(EditingDialogs.ToFootnoteClearing(null));

    [Fact]
    public void FootnotesInSelection_OffersTheThreeChoicesAndCancel() =>
        Assert.Equal(["Keep footnotes", "Remove references", "Inline the text", "Cancel"], EditingDialogs.FootnotesInSelection.Choices.Select(choice => choice.Label));
}
