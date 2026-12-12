using System;

internal enum KeyKind
{
    Tap,        // a key or shortcut, on mouse up
    Text,       // characters, on mouse up
    Hold,       // held while the mouse button is down (🎤 = Ctrl+Space)
    Repeat,     // on mouse down, then repeating while held (the delete keys)
    Fold,       // opens or closes the fold-out row
    Screenshot  // Print Screen, hiding the keypad first
}

internal sealed class KeyDef
{
    internal string Label;   // what the key shows (the 🎤 key draws a microphone instead)
    internal string Name;    // for tests and messages
    internal KeyKind Kind;
    internal Mods Mods;
    internal ushort Vk;
    internal string Text;
    internal int Row, Column, RowSpan = 1, ColumnSpan = 2;

    internal bool IsMic { get { return Kind == KeyKind.Hold; } }

    // Keys show a glyph wherever its meaning is obvious, words only where it isn't (Del, ⌫ Word,
    // Ctrl ⏎, 100%). Labels made only of glyphs are drawn larger than labels with words.
    // ⏎ ⇧ ↶ ↷ ␣ ⎙ ⊖ ⊕ are drawn as shapes by the keypad (Windows' fonts turn some into coloured
    // emoji, and ⎙ ⊖ ⊕ stand for a camera and magnifiers no font has).
    internal bool BigLabel
    {
        get
        {
            foreach (string part in Label.Split(' '))
                if (part.Length != 1)
                    return false;
            return true;
        }
    }

    // Typed punctuation gets its own bigger, bold font: . , ' and : are tiny in a normal one.
    internal bool IsPunctuation { get { return Kind == KeyKind.Text && Label == Text; } }

    // ? and ! are full-height glyphs, so in that font they would tower over the rest: they get a smaller size.
    internal bool IsTallPunctuation { get { return Label == "?" || Label == "!"; } }

    // A copy of this key placed at a grid position.
    internal KeyDef At(int row, int column, int columnSpan, int rowSpan = 1)
    {
        var copy = (KeyDef)MemberwiseClone();
        copy.Row = row;
        copy.Column = column;
        copy.ColumnSpan = columnSpan;
        copy.RowSpan = rowSpan;
        return copy;
    }
}

// Every key, once. The layouts below place copies of these.
internal static class Keys
{
    internal static readonly KeyDef Mic = new KeyDef { Label = "🎤", Name = "Dictate (Ctrl+Space)", Kind = KeyKind.Hold, Mods = Mods.Ctrl, Vk = KeySender.VkSpace };
    internal static readonly KeyDef Period = Char(".");
    internal static readonly KeyDef Comma = Char(",");
    internal static readonly KeyDef Question = Char("?");
    internal static readonly KeyDef Quote = Char("\"");
    internal static readonly KeyDef Space = new KeyDef { Label = "␣", Name = "Type a space", Kind = KeyKind.Text, Text = " " };
    internal static readonly KeyDef Undo = Shortcut("↶", "Undo (Ctrl+Z)", KeyKind.Tap, Mods.Ctrl, KeySender.VkZ);
    internal static readonly KeyDef Redo = Shortcut("↷", "Redo (Ctrl+Y)", KeyKind.Tap, Mods.Ctrl, KeySender.VkY);
    internal static readonly KeyDef PrintScreen = Shortcut("⎙", "Print Screen", KeyKind.Screenshot, Mods.None, KeySender.VkPrintScreen);
    internal static readonly KeyDef Backspace = Shortcut("⌫", "Backspace", KeyKind.Repeat, Mods.None, KeySender.VkBackspace);
    internal static readonly KeyDef DeleteWord = Shortcut("⌫ Word", "Delete word (Ctrl+Backspace)", KeyKind.Repeat, Mods.Ctrl, KeySender.VkBackspace);
    internal static readonly KeyDef Delete = Shortcut("Del", "Delete", KeyKind.Repeat, Mods.None, KeySender.VkDelete);
    internal static readonly KeyDef Enter = Shortcut("⏎", "Enter", KeyKind.Tap, Mods.None, KeySender.VkEnter);
    internal static readonly KeyDef ShiftEnter = Shortcut("⇧ ⏎", "Shift+Enter", KeyKind.Tap, Mods.Shift, KeySender.VkEnter);
    internal static readonly KeyDef CtrlEnter = Shortcut("Ctrl ⏎", "Ctrl+Enter", KeyKind.Tap, Mods.Ctrl, KeySender.VkEnter);
    internal static readonly KeyDef More = new KeyDef { Label = "⋯", Name = "More keys", Kind = KeyKind.Fold };
    internal static readonly KeyDef ZoomOut = Shortcut("⊖", "Zoom out (Ctrl+Numpad −)", KeyKind.Tap, Mods.Ctrl, KeySender.VkSubtract);
    internal static readonly KeyDef ZoomIn = Shortcut("⊕", "Zoom in (Ctrl+Numpad +)", KeyKind.Tap, Mods.Ctrl, KeySender.VkAdd);
    internal static readonly KeyDef ZoomReset = Shortcut("100%", "Reset zoom (Ctrl+0)", KeyKind.Tap, Mods.Ctrl, KeySender.VkZero);
    internal static readonly KeyDef Exclamation = Char("!");
    internal static readonly KeyDef Colon = Char(":");
    internal static readonly KeyDef Apostrophe = Char("'");

    private static KeyDef Char(string text)
    {
        return new KeyDef { Label = text, Name = "Type " + text, Kind = KeyKind.Text, Text = text };
    }

    private static KeyDef Shortcut(string label, string name, KeyKind kind, Mods mods, ushort vk)
    {
        return new KeyDef { Label = label, Name = name, Kind = kind, Mods = mods, Vk = vk };
    }
}

// Where every key sits. A grid column is half a key wide; a row is one key tall. The fold-out row
// (Fold, Row 0) goes below the main rows when ⋯ is open.
internal sealed class KeyLayout
{
    internal string Name;
    internal int Columns, MainRows;
    internal KeyDef[] Main, Fold;

    // Wide and low: two rows, 23 half-keys across.
    internal static readonly KeyLayout TwoRows = new KeyLayout
    {
        Name = "Two rows", Columns = 23, MainRows = 2,
        Main = new[]
        {
            Keys.Mic.At(0, 0, 3, 2),
            Keys.Period.At(0, 3, 2), Keys.Comma.At(0, 5, 2), Keys.Question.At(0, 7, 2), Keys.Quote.At(0, 9, 2),
            Keys.Space.At(0, 11, 3), Keys.Undo.At(0, 14, 3), Keys.Redo.At(0, 17, 3), Keys.PrintScreen.At(0, 20, 3),
            Keys.Backspace.At(1, 3, 2), Keys.DeleteWord.At(1, 5, 3), Keys.Delete.At(1, 8, 3),
            Keys.Enter.At(1, 11, 4), Keys.ShiftEnter.At(1, 15, 3), Keys.CtrlEnter.At(1, 18, 3), Keys.More.At(1, 21, 2),
        },
        Fold = new[]
        {
            Keys.ZoomOut.At(0, 0, 4), Keys.ZoomIn.At(0, 4, 4), Keys.ZoomReset.At(0, 8, 4),
            Keys.Exclamation.At(0, 12, 2), Keys.Colon.At(0, 14, 2), Keys.Apostrophe.At(0, 16, 2),
        },
    };

    // Narrower and taller: three rows, 17 half-keys across. Typing keys, then fixing, then sending.
    internal static readonly KeyLayout ThreeRows = new KeyLayout
    {
        Name = "Three rows", Columns = 17, MainRows = 3,
        Main = new[]
        {
            Keys.Mic.At(0, 0, 3, 3),
            Keys.Period.At(0, 3, 2), Keys.Comma.At(0, 5, 2), Keys.Question.At(0, 7, 2), Keys.Quote.At(0, 9, 2),
            Keys.Space.At(0, 11, 3), Keys.PrintScreen.At(0, 14, 3),
            Keys.Undo.At(1, 3, 3), Keys.Redo.At(1, 6, 3), Keys.Backspace.At(1, 9, 2), Keys.DeleteWord.At(1, 11, 3), Keys.Delete.At(1, 14, 3),
            Keys.Enter.At(2, 3, 5), Keys.ShiftEnter.At(2, 8, 3), Keys.CtrlEnter.At(2, 11, 4), Keys.More.At(2, 15, 2),
        },
        Fold = new[]
        {
            Keys.ZoomOut.At(0, 0, 3), Keys.ZoomIn.At(0, 3, 3), Keys.ZoomReset.At(0, 6, 3),
            Keys.Exclamation.At(0, 9, 2), Keys.Colon.At(0, 11, 2), Keys.Apostrophe.At(0, 13, 2),
        },
    };

    internal static readonly KeyLayout[] All = { TwoRows, ThreeRows };
}
