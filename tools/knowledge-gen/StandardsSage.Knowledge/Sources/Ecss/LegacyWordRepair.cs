// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using OpenMcdf;

    /// <summary>
    /// Repairs, in a file in the older format of Word, the characters that the conversion would change without a word: a
    /// non-breaking hyphen would disappear, and an inserted symbol would become an opening parenthesis.
    /// </summary>
    /// <remarks>
    /// The format is described by Microsoft in [MS-DOC], whose names are used here. The repair changes characters and
    /// their formatting where they are, so every place in the file stays the same.
    /// </remarks>
    internal static class LegacyWordRepair
    {
        /// <summary>The stream that holds the text, and the formatting of its characters.</summary>
        private const string DocumentStream = "WordDocument";

        /// <summary>The character that stands for a non-breaking hyphen.</summary>
        private const char NonBreakingHyphen = '\u001E';

        /// <summary>The character that stands where a symbol was inserted.</summary>
        private const char SymbolPlace = '(';

        /// <summary>The property that says which symbol is there: a font and a character (<c>sprmCSymbol</c>).</summary>
        private const ushort SymbolProperty = 0x6A09;

        /// <summary>The property that says which font the text has (<c>sprmCRgFtc0</c>).</summary>
        private const ushort FontProperty = 0x4A4F;

        /// <summary>How many bytes the property of a symbol takes.</summary>
        private const int SymbolLength = 6;

        /// <summary>How many bytes the property of a font takes.</summary>
        private const int FontLength = 4;

        /// <summary>The size of a page that holds the formatting of characters.</summary>
        private const int PageSize = 512;

        /// <summary>Repairs a file.</summary>
        /// <param name="file">The content of the file, which is changed.</param>
        /// <exception cref="InvalidDataException">It holds a symbol that cannot be kept.</exception>
        public static void Repair(byte[] file)
        {
            ArgumentNullException.ThrowIfNull(file);

            using var stream = new MemoryStream(file);
            using var root = RootStorage.Open(stream, StorageModeFlags.LeaveOpen);

            var document = ReadAll(root, DocumentStream);
            var table = ReadAll(root, (UInt16(document, 0x0A) & 0x0200) == 0 ? "0Table" : "1Table");
            var pieces = Pieces(document, table);

            foreach (var piece in pieces)
            {
                ReplaceHyphens(document, piece);
            }

            foreach (var page in FormattingPages(document, table))
            {
                ReplaceSymbols(document, page, pieces);
            }

            using var target = root.OpenStream(DocumentStream);
            target.Write(document);
            target.Flush();
            root.Flush(false);
        }

        /// <summary>Reads a stream of the file.</summary>
        /// <param name="root">The file.</param>
        /// <param name="name">The name of the stream.</param>
        /// <returns>Its content.</returns>
        private static byte[] ReadAll(RootStorage root, string name)
        {
            using var stream = root.OpenStream(name);
            var content = new byte[stream.Length];
            stream.ReadExactly(content);

            return content;
        }

        /// <summary>Finds where the text is (<c>PlcPcd</c>). It is in pieces, in the order in which it was written.</summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="table">The stream that says where everything is.</param>
        /// <returns>The pieces.</returns>
        private static List<Piece> Pieces(byte[] document, byte[] table)
        {
            var at = Int32(document, 0x01A2);

            // Changes to the formatting come first, each with its length.
            while (table[at] == 1)
            {
                at += 3 + UInt16(table, at + 1);
            }

            var count = (Int32(table, at + 1) - 4) / 12;
            var positions = at + 5;
            var descriptions = positions + (4 * (count + 1));

            return
            [
                .. Enumerable.Range(0, count).Select(index =>
                {
                    var length = Int32(table, positions + (4 * index) + 4) - Int32(table, positions + (4 * index));
                    var place = Int32(table, descriptions + (8 * index) + 2);
                    var isNarrow = (place & 0x40000000) != 0;
                    var start = (place & 0x3FFFFFFF) / (isNarrow ? 2 : 1);

                    return new Piece(start, start + (length * (isNarrow ? 1 : 2)), isNarrow ? 1 : 2);
                }),
            ];
        }

        /// <summary>Finds the pages with the formatting of the characters (<c>PlcBteChpx</c>).</summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="table">The stream that says where everything is.</param>
        /// <returns>Where each page starts.</returns>
        private static IEnumerable<int> FormattingPages(byte[] document, byte[] table)
        {
            var at = Int32(document, 0x00FA);
            var count = (Int32(document, 0x00FE) - 4) / 8;

            return Enumerable.Range(0, count).Select(index => (Int32(table, at + (4 * (count + 1 + index))) & 0x3FFFFF) * PageSize);
        }

        /// <summary>Makes the non-breaking hyphens of a piece ordinary ones.</summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="piece">The piece.</param>
        private static void ReplaceHyphens(byte[] document, Piece piece)
        {
            for (var place = piece.Start; place < piece.End; place += piece.Width)
            {
                if (Character(document, place, piece.Width) == NonBreakingHyphen)
                {
                    document[place] = (byte)'-';
                }
            }
        }

        /// <summary>
        /// Makes the symbols of a page characters in the font of the symbol, which a conversion keeps.
        /// </summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="page">Where the page starts (<c>ChpxFkp</c>).</param>
        /// <param name="pieces">Where the text is.</param>
        private static void ReplaceSymbols(byte[] document, int page, List<Piece> pieces)
        {
            var count = document[page + PageSize - 1];

            // Several stretches of text can share their formatting. A symbol is a part of it, so they have the same one.
            var stretches = Enumerable.Range(0, count)
                .Select(index => (
                    Start: Int32(document, page + (4 * index)),
                    End: Int32(document, page + (4 * index) + 4),
                    Formatting: page + (2 * document[page + (4 * (count + 1)) + index])))
                .Where(stretch => stretch.Formatting != page)
                .GroupBy(stretch => stretch.Formatting);

            foreach (var stretch in stretches)
            {
                if (SymbolIn(document, stretch.Key) is not { } property)
                {
                    continue;
                }

                var symbol = UInt16(document, property + 4);
                var places = stretch.SelectMany(each => Places(document, each.Start, each.End, pieces)).ToList();

                foreach (var (place, width) in places)
                {
                    Write(document, place, width, symbol);
                }

                if (places.Count > 0)
                {
                    GiveFont(document, stretch.Key, property);
                }
            }
        }

        /// <summary>Finds the property of a symbol.</summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="formatting">Where the formatting starts, with its length first (<c>Chpx</c>).</param>
        /// <returns>Where the last one is, since that counts; <c>null</c> when there is none.</returns>
        private static int? SymbolIn(byte[] document, int formatting)
        {
            int? found = null;
            var end = formatting + 1 + document[formatting];

            for (var at = formatting + 1; at + 2 < end;)
            {
                var property = UInt16(document, at);

                if (property == SymbolProperty)
                {
                    found = at;
                }

                // The three highest bits say how long the value is.
                at += 2 + (property >> 13) switch
                {
                    0 or 1 => 1,
                    3 => 4,
                    6 => 1 + document[at + 2],
                    7 => 3,
                    _ => 2,
                };
            }

            return found;
        }

        /// <summary>Finds where symbols stand in a stretch of text.</summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="start">Where it starts.</param>
        /// <param name="end">Where it ends.</param>
        /// <param name="pieces">Where the text is.</param>
        /// <returns>The place and the width of each.</returns>
        private static IEnumerable<(int Place, int Width)> Places(byte[] document, int start, int end, List<Piece> pieces)
        {
            if (pieces.Find(piece => start >= piece.Start && start < piece.End) is not { } within)
            {
                yield break;
            }

            for (var place = start; place < Math.Min(end, within.End); place += within.Width)
            {
                if (Character(document, place, within.Width) == SymbolPlace)
                {
                    yield return (place, within.Width);
                }
            }
        }

        /// <summary>Writes the character of a symbol.</summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="place">The place.</param>
        /// <param name="width">How many bytes a character takes there.</param>
        /// <param name="symbol">The character. In a symbol font it can be from U+F000 on.</param>
        /// <exception cref="InvalidDataException">There is no room for it.</exception>
        private static void Write(byte[] document, int place, int width, ushort symbol)
        {
            if (width == 2)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(document.AsSpan(place), symbol);
            }
            else if (symbol is <= 0x00FF or >= 0xF000 and <= 0xF0FF)
            {
                document[place] = (byte)symbol;
            }
            else
            {
                throw new InvalidDataException($"it holds an inserted symbol, U+{symbol:X4}, that would be lost");
            }
        }

        /// <summary>
        /// Puts the property of a font in place of that of a symbol, at the end, where it goes before any other font. It is
        /// shorter, so the formatting is too.
        /// </summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="formatting">Where the formatting starts.</param>
        /// <param name="property">Where the property of the symbol is.</param>
        private static void GiveFont(byte[] document, int formatting, int property)
        {
            var font = UInt16(document, property + 2);
            var end = formatting + 1 + document[formatting];
            document.AsSpan((property + SymbolLength)..end).CopyTo(document.AsSpan(property));

            var last = end - SymbolLength;
            BinaryPrimitives.WriteUInt16LittleEndian(document.AsSpan(last), FontProperty);
            BinaryPrimitives.WriteUInt16LittleEndian(document.AsSpan(last + 2), font);
            document[formatting] -= SymbolLength - FontLength;
        }

        /// <summary>Reads a character of the text.</summary>
        /// <param name="document">The stream with the text.</param>
        /// <param name="place">The place.</param>
        /// <param name="width">How many bytes it takes.</param>
        /// <returns>The character.</returns>
        private static int Character(byte[] document, int place, int width) => width == 1 ? document[place] : UInt16(document, place);

        /// <summary>Reads a number of two bytes.</summary>
        /// <param name="content">What to read from.</param>
        /// <param name="place">The place.</param>
        /// <returns>The number.</returns>
        private static ushort UInt16(byte[] content, int place) => BinaryPrimitives.ReadUInt16LittleEndian(content.AsSpan(place));

        /// <summary>Reads a number of four bytes.</summary>
        /// <param name="content">What to read from.</param>
        /// <param name="place">The place.</param>
        /// <returns>The number.</returns>
        private static int Int32(byte[] content, int place) => BinaryPrimitives.ReadInt32LittleEndian(content.AsSpan(place));

        /// <summary>A part of the text.</summary>
        /// <param name="Start">Where it starts in the stream.</param>
        /// <param name="End">The place after it.</param>
        /// <param name="Width">How many bytes a character takes.</param>
        private sealed record Piece(int Start, int End, int Width);
    }
}
