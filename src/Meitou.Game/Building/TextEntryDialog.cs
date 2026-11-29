using System.Globalization;
using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Title;
using Meitou.Game.Ui;
using Meitou.Simulation.Construction;

namespace Meitou.Game.Building;

/// <summary>
/// Meitou's text entry dialog on the building panel (docs/game/ui-screens.md "Selected building"): the message box with a hint and a text box,
/// whose accept button hands the text typed on, Cancel or Esc changing nothing. The panel's Rename (<see cref="AskName"/>) sends
/// <see cref="RenameSite"/> with it (empty gives back the record's name); a click on a production hold's number (<see cref="ProductionHoldRows"/>)
/// asks for an amount.
/// </summary>
sealed class TextEntryDialog(PlayerInterface player)
{
    /// <summary>
    /// The text box's widget name.
    /// </summary>
    internal const string Box = "rename-box";

    /// <summary>
    /// The message screen the dialog shows in.
    /// </summary>
    const string Screen = "message";

    /// <summary>
    /// The text typed so far.
    /// </summary>
    string _text = "";

    /// <summary>
    /// The hint over the box.
    /// </summary>
    string _hint = "";

    /// <summary>
    /// The most characters the box takes.
    /// </summary>
    int _maxLength = RenameSite.MaxLength;

    /// <summary>
    /// Whether the text box still has to take the typing focus (the first frame after opening).
    /// </summary>
    bool _focusPending;

    /// <summary>
    /// Opens the rename dialog for site <paramref name="site"/> with <paramref name="current"/> in the box.
    /// </summary>
    internal void AskName(string site, string current) =>
        Ask(Loc.Tr("Rename"), Loc.Tr("Leave it empty for the building's own name."), current, RenameSite.MaxLength,
            text => player.Say(new RenameSite(site, text) { Tick = player.Session.World.Tick }));

    /// <summary>
    /// Opens the dialog captioned <paramref name="caption"/> (also its accept button) with <paramref name="hint"/> over the box and
    /// <paramref name="current"/> in it, at most <paramref name="maxLength"/> characters; accepting plays the click and hands the text to
    /// <paramref name="accept"/>.
    /// </summary>
    internal void Ask(string caption, string hint, string current, int maxLength, Action<string> accept)
    {
        _text = current;
        _hint = hint;
        _maxLength = maxLength;
        _focusPending = true;
        var upper = caption.ToUpperInvariant();
        player.Frontend.PendingConfirmation = new(upper, "", () => Accept(accept), upper, Cancel: TitleMenu.UpperTr("CANCEL")) { NameEntry = true };
        player.FaithfulScreens.Open(Screen);
        player.FaithfulScreens.SetText(Screen, Box, current);
        player.UpdateMenuPause();
    }

    /// <summary>
    /// An event of the text box (its typed text is kept); false for any other event (a button).
    /// </summary>
    internal bool NameAction(MyGuiEvent e)
    {
        if (e.Widget != Box) return false;

        if (e.Action == "text") _text = e.Text;
        return true;
    }

    /// <summary>
    /// The dialog's content in the message text's area: the hint in its upper half, the text box in its lower half.
    /// </summary>
    internal void AddNameRow(List<UiControl> controls)
    {
        if (controls.FirstOrDefault(c => c.Name == "MessageText") is not { } text) return;

        var area = text.Bounds;
        float half = area.Height / 2;
        AddHint(controls, new(area.X, area.Y, area.Width, half));
        AddBox(controls, new(area.X, area.Y + half + (half - 30 * player.UiScale) / 2, area.Width, 30 * player.UiScale));
    }

    /// <summary>
    /// The hint over the box, centred in the Main colour.
    /// </summary>
    void AddHint(List<UiControl> controls, UiRect at)
    {
        var properties = new Dictionary<string, string>
        {
            ["FontName"] = "Kenshi_StandardFont_Medium",
            ["TextColour"] = PlayerInterface.MainColour,
            ["TextAlign"] = "Center",
            ["WordWrap"] = "true",
        };
        controls.Add(new("rename-hint", "TextBox", at, _hint, "", "", true, properties, Vector4.Zero, Pickable: false));
    }

    /// <summary>
    /// The text box with the text typed, focused on the first frame, with the caret while it has the focus.
    /// </summary>
    void AddBox(List<UiControl> controls, UiRect at)
    {
        var properties = new Dictionary<string, string>
        {
            ["FontName"] = "Kenshi_StandardFont_Medium",
            ["TextColour"] = PlayerInterface.MainColour,
            ["TextAlign"] = "Left VCenter",
            ["MaxTextLength"] = _maxLength.ToString(CultureInfo.InvariantCulture),
        };
        var box = new UiControl(Box, "EditBox", at, _text, "", "Kenshi_EditBox", true, properties, Vector4.Zero);
        if (_focusPending)
        {
            _focusPending = false;
            player.FaithfulScreens.FocusDecoratedEdit(Screen, box);
        }

        controls.Add(WithCaret(box));
    }

    /// <summary>
    /// <paramref name="box"/> drawn focused with the caret and selection while it has the typing focus.
    /// </summary>
    UiControl WithCaret(UiControl box)
    {
        if (player.FaithfulScreens.Focus is not { Screen: Screen, Widget: Box } focus) return box;

        var properties = new Dictionary<string, string>(box.Properties, StringComparer.Ordinal)
        {
            ["Focused"] = "true",
            ["CaretIndex"] = focus.Caret.ToString(CultureInfo.InvariantCulture),
            ["SelectionStart"] = focus.SelectionStart.ToString(CultureInfo.InvariantCulture),
            ["SelectionLength"] = focus.SelectionLength.ToString(CultureInfo.InvariantCulture),
        };
        return box with { Properties = properties };
    }

    /// <summary>
    /// The accept button: the click sound, then the text typed goes to <paramref name="accept"/>.
    /// </summary>
    void Accept(Action<string> accept)
    {
        player.InterfaceSounds.Sound("General_Click");
        accept(_text);
    }
}
