using Bugadillo.Core.Dialogs;
using Microsoft.AspNetCore.Components.Web;

namespace Bugadillo.UI.Tests;

public sealed class DialogHostTests : UiTestContext
{
    private static readonly DialogRequest Question = new("Question", "Pick one.", [new("a", "First"), new("b", "Second", IsDefault: true)]);

    // Starts the dialog on the renderer's thread without waiting for its answer.
    private async Task<Task<DialogResult?>> ShowAsync(IRenderedComponent<DialogHost> host, DialogRequest request)
    {
        Task<DialogResult?> answer = null!;
        await host.InvokeAsync(() => { answer = Dialogs.ShowAsync(request); });
        return answer;
    }

    [Fact]
    public void ShowsNothingWithoutADialog() =>
        Assert.Empty(Render<DialogHost>().FindAll(".dialog"));

    [Fact]
    public async Task ShowsTheDialogAndAnswersWithTheClickedChoice()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, Question);

        host.WaitForAssertion(() => Assert.Equal("Question", host.Find("#dialog-title").TextContent));
        Assert.Equal("dialog", host.Find(".dialog").GetAttribute("role"));
        Assert.Equal("true", host.Find(".dialog").GetAttribute("aria-modal"));
        Assert.Contains("default", host.FindAll(".dialog-button")[1].ClassList);

        host.FindAll(".dialog-button")[0].Click();

        Assert.Equal("a", (await answer)!.Choice);
        host.WaitForAssertion(() => Assert.Empty(host.FindAll(".dialog")));
    }

    [Fact]
    public async Task Checkboxes_StartAsRequested_AndAnswerWithTheirState()
    {
        var request = Question with { Checkboxes = [new("one", "One", IsChecked: true), new("two", "Two", IsChecked: false)] };
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, request);
        host.WaitForAssertion(() => Assert.Equal(2, host.FindAll(".dialog-checkbox input").Count));
        Assert.Equal(["One", "Two"], host.FindAll(".dialog-checkbox span").Select(label => label.TextContent));
        Assert.True(host.FindAll(".dialog-checkbox input")[0].HasAttribute("checked"));

        host.FindAll(".dialog-checkbox input")[0].Change(false);
        host.FindAll(".dialog-checkbox input")[1].Change(true);
        host.FindAll(".dialog-button")[0].Click();

        var result = (await answer)!;
        Assert.False(result.IsChecked("one"));
        Assert.True(result.IsChecked("two"));
    }

    [Fact]
    public async Task LinksLayout_HasNoMessage_ChoicesAsLinks_AndACloseButton()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, Question with { Message = null, Layout = DialogLayout.Links });
        host.WaitForAssertion(() => Assert.Equal(2, host.FindAll(".dialog-links .dialog-link").Count));

        Assert.Empty(host.FindAll(".dialog-message"));
        Assert.Empty(host.FindAll(".dialog-button"));
        Assert.False(host.Find(".dialog").HasAttribute("aria-describedby"));
        Assert.Equal("Close", host.Find(".dialog-header .dialog-close").GetAttribute("aria-label"));

        host.Find(".dialog-close").Click();

        Assert.Null(await answer);
    }

    [Fact]
    public async Task ButtonsLayout_HasNoCloseButton()
    {
        var host = Render<DialogHost>();
        await ShowAsync(host, Question);
        host.WaitForAssertion(() => host.Find(".dialog-message"));

        Assert.Empty(host.FindAll(".dialog-close"));
        Assert.Equal("dialog-message", host.Find(".dialog").GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task Checkboxes_AreKeptOnOneLineWhileTheyFit_UntilTheDialogCloses()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, Question with { Checkboxes = [new("one", "One", IsChecked: true)] });
        host.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "keepOnOneLine"));

        await host.InvokeAsync(Dialogs.Cancel);
        await answer;

        host.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "dispose"));
    }

    [Fact]
    public async Task WithoutCheckboxes_NothingIsKeptOnOneLine()
    {
        var host = Render<DialogHost>();
        await ShowAsync(host, Question);
        host.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "focusFirst"));

        Assert.Empty(host.FindAll(".dialog-checkboxes"));
        Assert.DoesNotContain(JSInterop.Invocations, invocation => invocation.Identifier == "keepOnOneLine");
    }

    [Fact]
    public async Task Enter_OnAFocusedChoice_IsLeftToThatChoice()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, Question with { Layout = DialogLayout.Links });
        host.WaitForAssertion(() => host.Find(".dialog-link"));

        host.FindAll(".dialog-link")[0].Focus();
        host.Find(".dialog").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.False(answer.IsCompleted);

        host.FindAll(".dialog-link")[0].Blur();
        host.Find(".dialog").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("b", (await answer)!.Choice);
    }

    [Fact]
    public async Task Escape_Cancels()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, Question);
        host.WaitForAssertion(() => host.Find(".dialog"));

        host.Find(".dialog").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.Null(await answer);
    }

    [Fact]
    public async Task Enter_ChoosesTheDefault()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, Question);
        host.WaitForAssertion(() => host.Find(".dialog"));

        host.Find(".dialog").KeyDown(new KeyboardEventArgs { Key = "a" });
        host.Find(".dialog").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("b", (await answer)!.Choice);
    }

    [Fact]
    public async Task Enter_WithoutADefault_DoesNothing()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, new DialogRequest("Q", "M", [new("a", "Only")]));
        host.WaitForAssertion(() => host.Find(".dialog"));

        host.Find(".dialog").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.False(answer.IsCompleted);
    }

    [Fact]
    public async Task NumberFields_AreSentWithTheAnswer()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, EditingDialogs.InsertTable(sizeLimit: 20));
        host.WaitForAssertion(() => Assert.Equal(2, host.FindAll("input[type=number]").Count));

        host.FindAll("input[type=number]")[0].Change("5");
        host.FindAll("input[type=number]")[1].Change("not a number");
        host.FindAll(".dialog-button")[0].Click();

        Assert.Equal((5, 3), EditingDialogs.ToTableSize(await answer));
    }

    [Fact]
    public async Task Focus_MovesIntoTheDialog_StaysThere_AndGoesBackAfterwards()
    {
        var host = Render<DialogHost>();
        var answer = await ShowAsync(host, Question);
        host.WaitForAssertion(() => host.Find(".dialog"));
        host.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "holdFocus"));

        await host.InvokeAsync(Dialogs.Cancel);
        await answer;

        host.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "restore"));
        var order = JSInterop.Invocations.Select(invocation => invocation.Identifier).ToList();
        Assert.True(order.IndexOf("captureFocus") < order.IndexOf("focusFirst"));
        Assert.True(order.IndexOf("focusFirst") < order.IndexOf("holdFocus"));
        Assert.True(order.IndexOf("dispose") < order.IndexOf("restore"));
    }

    [Fact]
    public async Task Focus_PrefersAFieldThenTheDefaultChoice()
    {
        var host = Render<DialogHost>();
        await ShowAsync(host, Question);

        host.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "focusFirst"));

        var focus = JSInterop.Invocations.First(invocation => invocation.Identifier == "focusFirst");
        Assert.Equal(["input", ".dialog-button.default", ".dialog-button", ".dialog-link"], focus.Arguments.Skip(1));
    }

    [Fact]
    public async Task ANewDialog_ReplacesTheShownOne()
    {
        var host = Render<DialogHost>();
        await ShowAsync(host, Question);
        await ShowAsync(host, new DialogRequest("Second", "M", [new("x", "X")]));

        host.WaitForAssertion(() => Assert.Equal("Second", host.Find("#dialog-title").TextContent));
    }

    [Fact]
    public async Task Disposing_StopsListening()
    {
        var host = Render<DialogHost>();
        await ShowAsync(host, Question);

        await DisposeComponentsAsync();

        Assert.Null(Record.Exception(Dialogs.Cancel));
    }
}
