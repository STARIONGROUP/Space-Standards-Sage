// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Xml;

    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using DocumentFormat.OpenXml.Vml.Office;
    using DocumentFormat.OpenXml.Wordprocessing;

    using StandardsSage.Knowledge.Records;

    using MathRun = DocumentFormat.OpenXml.Math.Run;
    using MathText = DocumentFormat.OpenXml.Math.Text;
    using OfficeMath = DocumentFormat.OpenXml.Math.OfficeMath;

    /// <summary>
    /// Reads a Word file with the Open XML SDK.
    /// </summary>
    public sealed class WordReader : IWordReader
    {
        /// <summary>Reads the paragraphs and the tables, in the order of the document.</summary>
        /// <param name="file">The file, in the newer format of Word (<c>.docx</c>).</param>
        /// <returns>
        /// What it holds, with every tracked change accepted. A cross-reference gives the text it shows, and a character of
        /// a symbol font the symbol.
        /// </returns>
        /// <exception cref="SourceRefusedException">It is not a Word file, or it is damaged.</exception>
        public WordContent Read(FileInfo file)
        {
            ArgumentNullException.ThrowIfNull(file);

            try
            {
                using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var document = WordprocessingDocument.Open(stream, isEditable: false);

                if (document.MainDocumentPart is not { } main)
                {
                    throw new SourceRefusedException($"'{file.Name}' holds no document");
                }

                var walk = new Walk(StyleNames(main));

                foreach (var block in Blocks(main, file.Name))
                {
                    walk.Visit(block, isInTable: false);
                }

                walk.End();

                return new WordContent(walk.Paragraphs, walk.Tables);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or XmlException
                or OpenXmlPackageException or UnauthorizedAccessException or FormatException or InvalidOperationException)
            {
                throw new SourceRefusedException($"'{file.Name}' cannot be read as a Word file: {exception.Message}", exception);
            }
        }

        /// <summary>
        /// Reads the parts of the body one by one. A standard is large, and the tree of a whole one is mostly work for the
        /// memory.
        /// </summary>
        /// <param name="main">The document.</param>
        /// <param name="name">The name of the file.</param>
        /// <returns>The paragraphs, the tables and what else is directly in the body.</returns>
        /// <exception cref="SourceRefusedException">It has no body.</exception>
        private static IEnumerable<OpenXmlElement> Blocks(MainDocumentPart main, string name)
        {
            using var reader = OpenXmlReader.Create(main);

            do
            {
                // What comes before the body is not text.
                if (!reader.Read())
                {
                    throw new SourceRefusedException($"'{name}' holds no document");
                }
            }
            while (reader.ElementType != typeof(Body));

            if (!reader.ReadFirstChild())
            {
                yield break;
            }

            do
            {
                if (reader.LoadCurrentElement() is { } block)
                {
                    yield return block;
                }
            }
            while (reader.ReadNextSibling());
        }

        /// <summary>Reads the names of the styles.</summary>
        /// <param name="main">The document.</param>
        /// <returns>The name of each style that has one, by its identifier.</returns>
        private static Dictionary<string, string> StyleNames(MainDocumentPart main)
        {
            var names = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var style in main.StyleDefinitionsPart?.Styles?.Elements<Style>() ?? [])
            {
                if (style.StyleId?.Value is { } id && style.StyleName?.Val?.Value is { } name)
                {
                    names[id] = name;
                }
            }

            return names;
        }

        /// <summary>One pass over a document.</summary>
        private sealed class Walk
        {
            /// <summary>The name of each style.</summary>
            private readonly Dictionary<string, string> styles;

            /// <summary>
            /// The fields that are open, the innermost last: whether the text is what the field shows, and no
            /// longer its instruction.
            /// </summary>
            private readonly List<bool> fields = [];

            /// <summary>The paragraphs in a text box of the paragraph that is being read.</summary>
            private readonly Queue<Paragraph> boxed = new();

            /// <summary>
            /// A paragraph whose end was deleted. Its text joins the next paragraph, which gives the style, as in Word.
            /// </summary>
            private Line? carried;

            /// <summary>The table that is being read, the outermost one.</summary>
            private WordTableBuilder? table;

            /// <summary>The font of the text that is being read, when it is given with it.</summary>
            private string? font;

            /// <summary>The height of the text that is being read.</summary>
            private WordHeight height;

            /// <summary>Initializes a new instance of the <see cref="Walk"/> class.</summary>
            /// <param name="styles">The name of each style.</param>
            public Walk(Dictionary<string, string> styles)
            {
                this.styles = styles;
            }

            /// <summary>Gets what was read.</summary>
            public List<WordParagraph> Paragraphs { get; } = [];

            /// <summary>Gets the tables that were read.</summary>
            public List<WordTable> Tables { get; } = [];

            /// <summary>Reads the paragraphs in an element.</summary>
            /// <param name="element">The element.</param>
            /// <param name="isInTable">Whether it is in a table.</param>
            public void Visit(OpenXmlElement element, bool isInTable)
            {
                if (IsGone(element))
                {
                    return;
                }

                if (element is Paragraph paragraph)
                {
                    this.Add(paragraph, isInTable);
                    this.AddBoxed(isInTable);

                    return;
                }

                // A paragraph joins no other one across the edge of a table or a cell.
                var isApart = element is Table or TableCell;
                var isOutermost = element is Table && this.table is null;

                if (isApart)
                {
                    this.End();
                }

                if (isOutermost)
                {
                    this.table = new WordTableBuilder(this.Paragraphs.Count);
                }

                this.StartPart(element);

                foreach (var child in element.ChildElements)
                {
                    this.Visit(child, isInTable || element is Table);
                }

                if (isApart)
                {
                    this.End();
                }

                if (isOutermost)
                {
                    this.Tables.Add(this.table!.Build(this.Paragraphs.Count));
                    this.table = null;
                }
            }

            /// <summary>Ends a stretch of text: a paragraph that found none to join stands on its own.</summary>
            public void End()
            {
                if (this.carried is { } alone)
                {
                    this.carried = null;

                    if (!string.IsNullOrWhiteSpace(alone.IsInTable ? alone.Text.ToWritten() : alone.Text.ToPlain()))
                    {
                        this.Keep(alone);
                    }
                }
            }

            /// <summary>
            /// Whether an element is not in the document any more once the changes are accepted, or says again what
            /// another says.
            /// </summary>
            /// <param name="element">The element.</param>
            /// <returns><c>true</c> when it is to be left out.</returns>
            private static bool IsGone(OpenXmlElement element) => element switch
            {
                DeletedRun or MoveFromRun or AlternateContentFallback => true,
                TableRow row => row.TableRowProperties?.GetFirstChild<Deleted>() is not null,
                _ => false,
            };

            /// <summary>
            /// Gives the mark for something that has no text. A drawing with a text box in it has.
            /// </summary>
            /// <param name="element">The element.</param>
            /// <returns>The mark, or <c>null</c> for anything else.</returns>
            private static string? MarkOf(OpenXmlElement element) => element switch
            {
                OfficeMath => "[formula]",
                EmbeddedObject when element.Descendants<OleObject>().Any(item => item.ProgId?.Value?.StartsWith("Equation", StringComparison.Ordinal) is true) => "[formula]",
                EmbeddedObject => "[object]",
                Drawing or Picture when !element.Descendants<Paragraph>().Any() && !IsLine(element) => "[picture]",
                _ => null,
            };

            /// <summary>
            /// Whether a drawing is one line, brace or frame, which only shows what belongs together. A sketch has several.
            /// </summary>
            /// <param name="drawing">The drawing.</param>
            /// <returns><c>true</c> when it is.</returns>
            private static bool IsLine(OpenXmlElement drawing)
            {
                var names = drawing.Descendants().Select(part => part.LocalName).ToList();

                return !names.Exists(name => name is "blip" or "imagedata" or "chart" or "relIds")
                    && names.Count(name => name is "wsp" or "shape" or "line" or "rect" or "roundrect" or "oval" or "polyline") == 1;
            }

            /// <summary>Gives the text of a formula that is a line of ordinary characters.</summary>
            /// <param name="formula">The formula.</param>
            /// <returns>The text, or <c>null</c> when it has a fraction, a power or anything else that is not on the line.</returns>
            private static string? TextOf(OfficeMath formula) =>
                formula.ChildElements.All(child => child is MathRun)
                    ? string.Concat(formula.Descendants<MathText>().Select(text => text.Text))
                    : null;

            /// <summary>Gives the height of the text of a run.</summary>
            /// <param name="run">The run.</param>
            /// <returns>The height.</returns>
            private static WordHeight HeightOf(Run run)
            {
                var alignment = run.RunProperties?.VerticalTextAlignment?.Val?.Value;

                if (alignment == VerticalPositionValues.Superscript)
                {
                    return WordHeight.Raised;
                }

                return alignment == VerticalPositionValues.Subscript ? WordHeight.Lowered : WordHeight.Normal;
            }

            /// <summary>Gives the key of a style.</summary>
            /// <param name="name">The name.</param>
            /// <returns>Its letters and digits, in lower case.</returns>
            private static string KeyOf(string name) =>
                string.Concat(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant));

            /// <summary>Reads the paragraphs in the text boxes of the last paragraph.</summary>
            /// <param name="isInTable">Whether they are in a table.</param>
            private void AddBoxed(bool isInTable)
            {
                var around = this.carried;
                this.carried = null;

                while (this.boxed.TryDequeue(out var inner))
                {
                    this.Add(inner, isInTable);
                }

                this.End();
                this.carried = around;
            }

            /// <summary>Starts a row or a cell, unless it is of a table within a table.</summary>
            /// <param name="element">The element.</param>
            private void StartPart(OpenXmlElement element)
            {
                if (element is not (TableRow or TableCell) || element.Ancestors<Table>().Skip(1).Any())
                {
                    return;
                }

                if (element is TableRow row)
                {
                    this.table?.StartRow(row);
                }
                else
                {
                    this.table?.StartCell((TableCell)element);
                }
            }

            /// <summary>Keeps a paragraph if it holds text, or if it is a heading: Word numbers one without text too.</summary>
            /// <param name="line">The paragraph.</param>
            private void Keep(Line line)
            {
                var stored = TextForm.Stored(line.Text.ToPlain());

                var written = TextForm.Stored(line.Text.ToWritten());

                if (stored.Length > 0 || WordHeading.Of(line.Style) is not null)
                {
                    this.Paragraphs.Add(new WordParagraph(line.Style, stored, line.IsInTable)
                    {
                        Written = written == stored ? null : written,
                        IsUnnumbered = line.IsUnnumbered,
                    });
                }
                else if (written.Length > 0 && !line.IsInTable && this.Paragraphs.Count > 0)
                {
                    var above = this.Paragraphs[^1];
                    this.Paragraphs[^1] = above with { Below = above.Below is null ? written : $"{above.Below}\n{written}" };
                }

                this.table?.Add(line.Text);
            }

            /// <summary>Reads a paragraph.</summary>
            /// <param name="paragraph">The paragraph.</param>
            /// <param name="isInTable">Whether it is in a table.</param>
            private void Add(Paragraph paragraph, bool isInTable)
            {
                var text = this.carried?.Text ?? new WordText();
                this.carried = null;

                foreach (var child in paragraph.ChildElements)
                {
                    this.Append(child, text);
                }

                // An instruction ends in its own paragraph. One that does not is damaged, for instance because its
                // end was deleted, and would hide the rest of the document.
                this.fields.RemoveAll(isResult => !isResult);

                var id = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value ?? string.Empty;
                var isUnnumbered = paragraph.ParagraphProperties?.NumberingProperties?.NumberingId?.Val?.Value == 0;
                var read = new Line(KeyOf(this.styles.GetValueOrDefault(id, id)), text, isInTable, isUnnumbered);
                var mark = paragraph.ParagraphProperties?.ParagraphMarkRunProperties;

                if (mark?.GetFirstChild<Deleted>() is not null || mark?.GetFirstChild<MoveFrom>() is not null)
                {
                    this.carried = read;
                }
                else
                {
                    this.Keep(read);
                }

                if (!isInTable && this.Tables.Count > 0 && this.Tables[^1].End == this.Paragraphs.Count && paragraph.Descendants().Any(part => MarkOf(part) is not null))
                {
                    this.Tables[^1] = this.Tables[^1] with { IsBeforePicture = true };
                }
            }

            /// <summary>Adds the text of an element.</summary>
            /// <param name="element">The element.</param>
            /// <param name="text">What to add it to.</param>
            private void Append(OpenXmlElement element, WordText text)
            {
                if (IsGone(element))
                {
                    return;
                }

                if (MarkOf(element) is { } mark)
                {
                    this.AppendMark(element, mark, text);

                    return;
                }

                switch (element)
                {
                    case Run run:
                        (this.font, this.height) = (run.RunProperties?.RunFonts?.Ascii?.Value, HeightOf(run));
                        this.AppendChildren(run, text);
                        (this.font, this.height) = (null, WordHeight.Normal);
                        break;
                    case Paragraph inner:
                        this.boxed.Enqueue(inner);
                        break;
                    case FieldChar field:
                        this.Follow(field);
                        break;
                    case OpenXmlLeafElement leaf:
                        text.Append(this.IsShown() ? this.TextOf(leaf) : null, this.height);
                        break;
                    default:
                        this.AppendChildren(element, text);
                        break;
                }
            }

            /// <summary>Adds the text of what is in an element.</summary>
            /// <param name="element">The element.</param>
            /// <param name="text">What to add it to.</param>
            private void AppendChildren(OpenXmlElement element, WordText text)
            {
                foreach (var child in element.ChildElements)
                {
                    this.Append(child, text);
                }
            }

            /// <summary>
            /// Adds something without text. Outside a table also a formula on one line is no part of the plain text, which has
            /// to be the same as in the EARM.
            /// </summary>
            /// <param name="element">The element.</param>
            /// <param name="mark">Its mark.</param>
            /// <param name="text">What to add it to.</param>
            private void AppendMark(OpenXmlElement element, string mark, WordText text)
            {
                if (!this.IsShown())
                {
                    return;
                }

                var line = element is OfficeMath formula ? TextOf(formula) : null;

                if (line is not null && this.table is not null)
                {
                    text.Append(line);
                }
                else
                {
                    text.AppendMark(line ?? mark);
                }
            }

            /// <summary>Whether what is read is shown: it is not the instruction of a field.</summary>
            /// <returns><c>true</c> when it is.</returns>
            private bool IsShown() => this.fields.TrueForAll(isResult => isResult);

            /// <summary>Gives the text of an element without parts.</summary>
            /// <param name="element">The element.</param>
            /// <returns>The text, or <c>null</c> when it has none.</returns>
            private string? TextOf(OpenXmlLeafElement element) => element switch
            {
                Text text => SymbolFont.Read(text.Text, this.font),
                SymbolChar { Char.Value: { } code, Font.Value: { } name } =>
                    SymbolFont.Of((char)ushort.Parse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture), name),
                TabChar => "\t",
                Break or CarriageReturn => "\n",
                NoBreakHyphen => "\u2011",
                SoftHyphen => "\u00AD",
                _ => null,
            };

            /// <summary>Follows a field: its instruction first, and then the text it shows.</summary>
            /// <param name="field">Where the field starts, turns to its text, or ends.</param>
            private void Follow(FieldChar field)
            {
                var type = field.FieldCharType?.Value;

                if (type == FieldCharValues.Begin)
                {
                    this.fields.Add(false);
                }
                else if (this.fields.Count > 0 && type == FieldCharValues.Separate)
                {
                    this.fields[^1] = true;
                }
                else if (this.fields.Count > 0 && type == FieldCharValues.End)
                {
                    this.fields.RemoveAt(this.fields.Count - 1);
                }
            }

            /// <summary>A paragraph while it is read.</summary>
            /// <param name="Style">The key of its style.</param>
            /// <param name="Text">Its text.</param>
            /// <param name="IsInTable">Whether it is in a table.</param>
            /// <param name="IsUnnumbered">Whether the numbering of its style is turned off.</param>
            private sealed record Line(string Style, WordText Text, bool IsInTable, bool IsUnnumbered);
        }
    }
}
