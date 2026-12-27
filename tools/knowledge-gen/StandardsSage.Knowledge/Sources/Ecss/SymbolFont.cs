// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.Collections.Frozen;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Reads the characters of the fonts that show a symbol where another font has a letter, such as µ for an m.
    /// </summary>
    internal static class SymbolFont
    {
        /// <summary>The name of the usual symbol font.</summary>
        internal const string Usual = "Symbol";

        /// <summary>What stands for a symbol that is not known here.</summary>
        public const string Unknown = "[symbol]";

        /// <summary>The first of the characters that Word gives to a symbol font (U+F000).</summary>
        private const char Private = '\uF000';

        /// <summary>The first character of a font.</summary>
        private const int First = 0x20;

        /// <summary>
        /// The font Symbol, from its character 20 (hexadecimal) on, in rows of sixteen. A zero is a character it does not
        /// have. The mu is the sign for micro, as the EARM mostly has it.
        /// </summary>
        private const string Symbol =
            " !∀#∃%&∋()∗+,−./"
            + "0123456789:;<=>?"
            + "≅ΑΒΧΔΕΦΓΗΙϑΚΛΜΝΟ"
            + "ΠΘΡΣΤΥςΩΞΨΖ[∴]⊥_"
            + "‾αβχδεφγηιϕκλµνο"
            + "πθρστυϖωξψζ{|}∼\0"
            + "\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0"
            + "\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0"
            + "€ϒ′≤⁄∞ƒ♣♦♥♠↔←↑→↓"
            + "°±″≥×∝∂•÷≠≡≈…⏐⎯↵"
            + "ℵℑℜ℘⊗⊕∅∩∪⊃⊇⊄⊂⊆∈∉"
            + "∠∇®©™∏√⋅¬∧∨⇔⇐⇑⇒⇓"
            + "◊〈®©™∑⎛⎜⎝⎡⎢⎣⎧⎨⎩⎪"
            + "\0〉∫⌠⎮⌡⎞⎟⎠⎤⎥⎦⎫⎬⎭\0";

        /// <summary>The marks of the fonts with pictures that the standards use, and those much like them.</summary>
        private static readonly FrozenDictionary<string, FrozenDictionary<int, char>> Pictures =
            new Dictionary<string, FrozenDictionary<int, char>>
            {
                ["Wingdings"] = new Dictionary<int, char>
                {
                    [0x20] = ' ',
                    [0x6C] = '●',
                    [0x6E] = '■',
                    [0x6F] = '□',
                    [0x71] = '❑',
                    [0x72] = '❒',
                    [0x75] = '◆',
                    [0x76] = '❖',
                    [0x9F] = '•',
                    [0xA7] = '▪',
                    [0xA8] = '◻',
                    [0xD8] = '➢',
                    [0xDF] = '←',
                    [0xE0] = '→',
                    [0xE1] = '↑',
                    [0xE2] = '↓',
                    [0xFB] = '✗',
                    [0xFC] = '✓',
                    [0xFD] = '☒',
                    [0xFE] = '☑',
                }.ToFrozenDictionary(),
                ["Wingdings 2"] = new Dictionary<int, char>
                {
                    [0x20] = ' ',
                    [0x4F] = '✗',
                    [0x50] = '✓',
                    [0x52] = '☑',
                    [0x53] = '☒',
                }.ToFrozenDictionary(),
                ["ZapfDingbats"] = new Dictionary<int, char>
                {
                    [0x20] = ' ',
                    [0x33] = '✓',
                    [0x34] = '✔',
                    [0x37] = '✗',
                    [0x38] = '✘',
                    [0x6C] = '●',
                    [0x6E] = '■',
                    [0x6F] = '❏',
                    [0x71] = '❑',
                    [0x72] = '❒',
                }.ToFrozenDictionary(),
            }.ToFrozenDictionary();

        /// <summary>Reads a text as its font shows it.</summary>
        /// <param name="text">The text.</param>
        /// <param name="font">The font; <c>null</c> when it is not given with the text.</param>
        /// <returns>
        /// The text, with its symbols as ordinary characters. A character of a symbol font within a text that names none is
        /// read as one of the font Symbol, which is the usual one.
        /// </returns>
        public static string Read(string text, string? font)
        {
            var symbols = font is Usual || (font is not null && Pictures.ContainsKey(font)) ? font : null;

            if (symbols is null && !text.Any(IsPrivate))
            {
                return text;
            }

            return string.Concat(text.Select(character => IsPrivate(character) || (symbols is not null && character is >= ' ' and <= '\u00FF')
                ? Of(character, symbols ?? Usual)
                : character.ToString()));
        }

        /// <summary>Reads a symbol that was inserted.</summary>
        /// <param name="character">The character in its font.</param>
        /// <param name="font">The font.</param>
        /// <returns>The symbol, or <see cref="Unknown"/>.</returns>
        public static string Of(char character, string font)
        {
            var code = IsPrivate(character) ? character - Private : character;
            var symbol = '\0';

            if (Pictures.TryGetValue(font, out var pictures))
            {
                symbol = pictures.GetValueOrDefault(code);
            }
            else if (font is Usual && code >= First && code - First < Symbol.Length)
            {
                symbol = Symbol[code - First];
            }
            else if (font is not Usual && !IsPrivate(character))
            {
                // An ordinary character of an ordinary font can be inserted as a symbol too.
                symbol = character;
            }

            return symbol == '\0' ? Unknown : symbol.ToString();
        }

        /// <summary>Whether a character is one of those that Word gives to a symbol font.</summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsPrivate(char character) => character is >= Private and <= '\uF0FF';
    }
}
