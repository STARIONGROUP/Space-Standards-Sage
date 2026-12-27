// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;

    using DocumentFormat.OpenXml.Wordprocessing;

    using NUnit.Framework;

    using OpenMcdf;

    using Quillwright.Doc;

    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    using static StandardsSage.Knowledge.Tests.SyntheticWord;

    using WordDocument = Quillwright.Model.WordDocument;

    /// <summary>
    /// Tests <see cref="LegacyWordRepair"/> through the conversion that uses it, on an old Word file made here.
    /// </summary>
    [TestFixture]
    public class LegacyWordRepairTests
    {
        /// <summary>The colour that marks the place of a symbol in the file, before the test puts the symbol there.</summary>
        private const string Colour = "123456";

        /// <summary>Where the text of a file made here starts.</summary>
        private const int TextStart = 1024;

        /// <summary>How far the pieces of its text are apart.</summary>
        private const int PieceSize = 64;

        /// <summary>Where the formatting of its symbols is.</summary>
        private const int Formatting = 712;

        private DirectoryInfo folder = null!;

        [SetUp]
        public void SetUp() =>
            this.folder = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"standards-sage-repair-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.folder.Delete(recursive: true);

        [Test]
        public async Task A_symbol_and_a_hyphen_that_does_not_break_survive_the_conversion()
        {
            var file = await this.OldWord(0xF0A3);

            Assert.That(await this.Converted(file), Is.EqualTo("The gizmo \u2264 5 (blue) of Table 5-1."));
        }

        [Test]
        public void In_text_of_one_byte_a_character_each_symbol_is_repaired_and_nothing_else()
        {
            byte[] bold = [0x35, 0x08, 0x01];
            var file = Narrow("a(b\u001Ec(", [(1, 2)], [.. Symbol(0xF0A3), .. bold]);

            LegacyWordRepair.Repair(file);
            var document = Document(file);

            Assert.Multiple(() =>
            {
                Assert.That(document[TextStart..(TextStart + 6)], Is.EqualTo(new byte[] { (byte)'a', 0xA3, (byte)'b', (byte)'-', (byte)'c', (byte)'(' }));
                Assert.That(document[Formatting..(Formatting + 8)], Is.EqualTo(new byte[] { 7, 0x35, 0x08, 0x01, 0x4F, 0x4A, 3, 0 }), "the font goes last, so it counts");
            });
        }

        [Test]
        public void Symbols_that_share_their_formatting_are_all_repaired()
        {
            var file = Narrow("(b(", [(0, 1), (2, 3)], Symbol(0xF0B1));

            LegacyWordRepair.Repair(file);

            Assert.That(Document(file)[TextStart..(TextStart + 3)], Is.EqualTo(new byte[] { 0xB1, (byte)'b', 0xB1 }));
        }

        [Test]
        public void Text_in_pieces_of_one_and_of_two_bytes_a_character_is_repaired_after_the_formatting_before_them()
        {
            // Two changes to the formatting, whose content looks like the start of the pieces.
            byte[] before = [1, 2, 0, 2, 2, 1, 1, 0, 2];
            const int Second = TextStart + PieceSize;

            // The letter U+1E28 has the byte of a bracket and that of a hyphen that does not break, and is neither.
            var file = InPieces(
                [("a(\u001Eb", 1), ("c(\u001E\u1E28", 2)], [(TextStart + 1, TextStart + 2), (Second + 2, Second + 8)], Symbol(0xF0A3), before);

            LegacyWordRepair.Repair(file);
            var document = Document(file);

            Assert.Multiple(() =>
            {
                Assert.That(document[TextStart..(TextStart + 4)], Is.EqualTo(new byte[] { (byte)'a', 0xA3, (byte)'-', (byte)'b' }));
                Assert.That(Encoding.Unicode.GetString(document, Second, 8), Is.EqualTo("c\uF0A3-\u1E28"));
            });
        }

        [Test]
        public void A_symbol_there_is_no_room_for_is_refused()
        {
            Assert.That(
                () => LegacyWordRepair.Repair(Narrow("(", [(0, 1)], Symbol(0x2264))),
                Throws.InstanceOf<InvalidDataException>().With.Message.Contains("U+2264"));
        }

        /// <summary>Makes the property of an inserted symbol, of font 3.</summary>
        /// <param name="character">The character.</param>
        /// <returns>The property.</returns>
        private static byte[] Symbol(ushort character) => [0x09, 0x6A, 3, 0, .. BitConverter.GetBytes(character)];

        /// <summary>
        /// Makes the parts of an old Word file that the repair looks at, with a text of one byte a character, as Word writes
        /// it. The library that writes the other file always takes two.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="symbols">Where the formatted stretches start and end.</param>
        /// <param name="properties">Their formatting.</param>
        /// <returns>The file.</returns>
        private static byte[] Narrow(string text, (int Start, int End)[] symbols, byte[] properties) =>
            InPieces([(text, 1)], [.. symbols.Select(symbol => (TextStart + symbol.Start, TextStart + symbol.End))], properties, []);

        /// <summary>Makes the parts of an old Word file that the repair looks at, with its text in pieces.</summary>
        /// <param name="pieces">The text of each piece, and how many bytes a character takes in it.</param>
        /// <param name="symbols">Where in the file the formatted stretches start and end.</param>
        /// <param name="properties">Their formatting.</param>
        /// <param name="before">What stands before the pieces: changes to the formatting.</param>
        /// <returns>The file.</returns>
        private static byte[] InPieces((string Text, int Width)[] pieces, (int Start, int End)[] symbols, byte[] properties, byte[] before)
        {
            const int Page = 512;
            const int Pages = 128;
            var document = new byte[TextStart + 512];
            var table = new byte[256];
            var descriptions = before.Length + 5 + (4 * (pieces.Length + 1));
            var characters = 0;

            // Where the text is.
            before.CopyTo(table, 0);
            table[before.Length] = 2;
            BitConverter.GetBytes(4 + (12 * pieces.Length)).CopyTo(table, before.Length + 1);

            for (var index = 0; index < pieces.Length; index++)
            {
                var (text, width) = pieces[index];
                var start = TextStart + (PieceSize * index);
                (width == 1 ? Encoding.Latin1 : Encoding.Unicode).GetBytes(text).CopyTo(document, start);
                characters += text.Length;
                BitConverter.GetBytes(characters).CopyTo(table, before.Length + 9 + (4 * index));
                BitConverter.GetBytes(width == 1 ? (start * 2) | 0x40000000 : start).CopyTo(table, descriptions + (8 * index) + 2);
            }

            // On which page its formatting is.
            BitConverter.GetBytes(1).CopyTo(table, Pages + 8);
            BitConverter.GetBytes(Pages).CopyTo(document, 0x00FA);
            BitConverter.GetBytes(12).CopyTo(document, 0x00FE);

            var end = TextStart + (PieceSize * (pieces.Length - 1)) + (pieces[^1].Text.Length * pieces[^1].Width);
            var edges = symbols.SelectMany(symbol => new[] { symbol.Start, symbol.End }).Append(TextStart).Append(end).Distinct().Order().ToList();

            for (var index = 0; index < edges.Count; index++)
            {
                BitConverter.GetBytes(edges[index]).CopyTo(document, Page + (4 * index));

                if (symbols.Any(symbol => symbol.Start == edges[index]))
                {
                    document[Page + (4 * edges.Count) + index] = (Formatting - Page) / 2;
                }
            }

            document[Page + 511] = (byte)(edges.Count - 1);
            document[Formatting] = (byte)properties.Length;
            properties.CopyTo(document, Formatting + 1);

            using var stream = new MemoryStream();

            using (var root = RootStorage.Create(stream, flags: StorageModeFlags.LeaveOpen))
            {
                foreach (var (name, content) in new[] { ("WordDocument", document), ("0Table", table) })
                {
                    using var part = root.CreateStream(name);
                    part.Write(content);
                }

                root.Flush(false);
            }

            return stream.ToArray();
        }

        private static byte[] Document(byte[] file)
        {
            using var root = RootStorage.Open(new MemoryStream(file));
            using var stream = root.OpenStream("WordDocument");
            var content = new byte[stream.Length];
            stream.ReadExactly(content);

            return content;
        }

        /// <summary>
        /// Writes an old Word file in which the first bracket is an inserted symbol, as Word keeps one: a bracket whose
        /// formatting names the font and the character.
        /// </summary>
        /// <param name="symbol">The character of the symbol.</param>
        /// <returns>The file.</returns>
        private async Task<FileInfo> OldWord(ushort symbol)
        {
            var marked = new Run(new RunProperties(new RunFonts { Ascii = "Symbol", HighAnsi = "Symbol" }, new Color { Val = Colour }), new Text("("));
            var source = new SyntheticWord()
                .Paragraph("Normal", Run("The gizmo "), marked, Run(" 5 (blue) of Table 5~1."))
                .Save(System.IO.Path.Combine(this.folder.FullName, "new.docx"));
            var file = new FileInfo(System.IO.Path.Combine(this.folder.FullName, "old.doc"));
            await DocWriter.SaveAsync(await WordDocument.LoadAsync(source.FullName), file.FullName);

            var bytes = await File.ReadAllBytesAsync(file.FullName);
            var colour = Single(bytes, [0x70, 0x68, 0x12, 0x34, 0x56, 0x00]);
            var font = FontOf(bytes, colour);
            byte[] property = [0x09, 0x6A, .. BitConverter.GetBytes(font), .. BitConverter.GetBytes(symbol)];
            property.CopyTo(bytes, colour);

            // The hyphen that does not break is a character of its own there.
            var width = Find(bytes, Encoding.Latin1.GetBytes("5~1")) is { } narrow ? (Place: narrow + 1, IsNarrow: true) : (Place: Single(bytes, Encoding.Unicode.GetBytes("5~1")) + 2, IsNarrow: false);
            bytes[width.Place] = 0x1E;
            await File.WriteAllBytesAsync(file.FullName, bytes);

            return file;
        }

        private async Task<string> Converted(FileInfo file)
        {
            var target = new FileInfo(System.IO.Path.Combine(this.folder.FullName, $"{Guid.NewGuid():N}.docx"));
            await new LegacyWordConverter(new SageKnowledgeOptions()).ConvertAsync(file, target);

            return new WordReader().Read(target).Paragraphs.Single().Text;
        }

        /// <summary>Finds which font the formatting around a place names.</summary>
        /// <param name="bytes">The file.</param>
        /// <param name="place">The place.</param>
        /// <returns>The number of the font.</returns>
        private static ushort FontOf(byte[] bytes, int place)
        {
            var from = place - 40;
            var at = bytes.AsSpan(from, 80).LastIndexOf([(byte)0x4F, (byte)0x4A]);

            Assert.That(at, Is.Not.Negative, "the formatting names a font");

            return BitConverter.ToUInt16(bytes, from + at + 2);
        }

        private static int? Find(byte[] bytes, byte[] part) => bytes.AsSpan().IndexOf(part) is >= 0 and var place ? place : null;

        private static int Single(byte[] bytes, byte[] part)
        {
            var place = Find(bytes, part);

            Assert.That(place, Is.Not.Null, "the file holds what the test looks for");

            return place!.Value;
        }
    }
}
