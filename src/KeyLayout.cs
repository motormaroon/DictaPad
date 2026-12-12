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
}

// Where every key sits. The grid is 23 half-key columns wide; a row is one key tall.
// Two main rows, and the fold-out row below them when ⋯ is open.
internal static class KeyLayout
{
    internal const int Columns = 23;
    internal const int MainRows = 2;

    internal static readonly KeyDef[] Main =
    {
        Hold("🎤", "Dictate (Ctrl+Space)", Mods.Ctrl, KeySender.VkSpace, 0, 0, 2, 3),
        Text(".", ".", 0, 3, 2),
        Text(",", ",", 0, 5, 2),
        Text("?", "?", 0, 7, 2),
        Text("\"", "\"", 0, 9, 2),
        Text("␣", " ", 0, 11, 3),
        Tap("↶", "Undo (Ctrl+Z)", Mods.Ctrl, KeySender.VkZ, 0, 14, 3),
        Tap("↷", "Redo (Ctrl+Y)", Mods.Ctrl, KeySender.VkY, 0, 17, 3),
        new KeyDef { Label = "⎙", Name = "Print Screen", Kind = KeyKind.Screenshot, Vk = KeySender.VkPrintScreen, Row = 0, Column = 20, ColumnSpan = 3 },

        Repeat("⌫", "Backspace", Mods.None, KeySender.VkBackspace, 1, 3, 2),
        Repeat("⌫ Word", "Delete word (Ctrl+Backspace)", Mods.Ctrl, KeySender.VkBackspace, 1, 5, 3),
        Repeat("Del", "Delete", Mods.None, KeySender.VkDelete, 1, 8, 3),
        Tap("⏎", "Enter", Mods.None, KeySender.VkEnter, 1, 11, 4),
        Tap("⇧ ⏎", "Shift+Enter", Mods.Shift, KeySender.VkEnter, 1, 15, 3),
        Tap("Ctrl ⏎", "Ctrl+Enter", Mods.Ctrl, KeySender.VkEnter, 1, 18, 3),
        new KeyDef { Label = "⋯", Name = "More keys", Kind = KeyKind.Fold, Row = 1, Column = 21, ColumnSpan = 2 },
    };

    // The fold-out row; Row 0 here means the first row below the main rows.
    internal static readonly KeyDef[] Fold =
    {
        Tap("⊖", "Zoom out (Ctrl+Numpad −)", Mods.Ctrl, KeySender.VkSubtract, 0, 0, 4),
        Tap("⊕", "Zoom in (Ctrl+Numpad +)", Mods.Ctrl, KeySender.VkAdd, 0, 4, 4),
        Tap("100%", "Reset zoom (Ctrl+0)", Mods.Ctrl, KeySender.VkZero, 0, 8, 4),
        Text("!", "!", 0, 12, 2),
        Text(":", ":", 0, 14, 2),
        Text("'", "'", 0, 16, 2),
    };

    private static KeyDef Tap(string label, string name, Mods mods, ushort vk, int row, int column, int span)
    {
        return new KeyDef { Label = label, Name = name, Kind = KeyKind.Tap, Mods = mods, Vk = vk, Row = row, Column = column, ColumnSpan = span };
    }

    private static KeyDef Repeat(string label, string name, Mods mods, ushort vk, int row, int column, int span)
    {
        return new KeyDef { Label = label, Name = name, Kind = KeyKind.Repeat, Mods = mods, Vk = vk, Row = row, Column = column, ColumnSpan = span };
    }

    private static KeyDef Text(string label, string text, int row, int column, int span)
    {
        return new KeyDef { Label = label, Name = "Type " + (text == " " ? "a space" : text), Kind = KeyKind.Text, Text = text, Row = row, Column = column, ColumnSpan = span };
    }

    private static KeyDef Hold(string label, string name, Mods mods, ushort vk, int row, int column, int rowSpan, int span)
    {
        return new KeyDef { Label = label, Name = name, Kind = KeyKind.Hold, Mods = mods, Vk = vk, Row = row, Column = column, RowSpan = rowSpan, ColumnSpan = span };
    }
}
