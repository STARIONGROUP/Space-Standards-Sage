// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Xml;

    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using DocumentFormat.OpenXml.Wordprocessing;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Reads a Word file with the Open XML SDK.
    /// </summary>
    public sealed class WordReader : IWordReader
    {
        /// <summary>Reads the paragraphs, in the order of the document.</summary>
        /// <param name="file">The file, in the newer format of Word (<c>.docx</c>).</param>
        /// <returns>
        /// The paragraphs that hold text, and the numbered headings without any, with every tracked change accepted. A cross-reference gives the text it
        /// shows.
        /// </returns>
        /// <exception cref="SourceRefusedException">It is not a Word file, or it is damaged.</exception>
        public IReadOnlyList<WordParagraph> Read(FileInfo file)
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

                return walk.Paragraphs;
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
            private WordParagraph? carried;

            /// <summary>Initializes a new instance of the <see cref="Walk"/> class.</summary>
            /// <param name="styles">The name of each style.</param>
            public Walk(Dictionary<string, string> styles)
            {
                this.styles = styles;
            }

            /// <summary>Gets what was read.</summary>
            public List<WordParagraph> Paragraphs { get; } = [];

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

                if (isApart)
                {
                    this.End();
                }

                foreach (var child in element.ChildElements)
                {
                    this.Visit(child, isInTable || element is Table);
                }

                if (isApart)
                {
                    this.End();
                }
            }

            /// <summary>Ends a stretch of text: a paragraph that found none to join stands on its own.</summary>
            public void End()
            {
                if (this.carried is { } alone)
                {
                    this.carried = null;

                    if (!string.IsNullOrWhiteSpace(alone.Text))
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

            /// <summary>Keeps a paragraph if it holds text, or if it is a heading: Word numbers one without text too.</summary>
            /// <param name="paragraph">The paragraph, with its text as it is in the file.</param>
            private void Keep(WordParagraph paragraph)
            {
                var stored = TextForm.Stored(paragraph.Text);

                if (stored.Length > 0 || WordHeading.Of(paragraph.Style) is not null)
                {
                    this.Paragraphs.Add(paragraph with { Text = stored });
                }
            }

            /// <summary>Reads a paragraph.</summary>
            /// <param name="paragraph">The paragraph.</param>
            /// <param name="isInTable">Whether it is in a table.</param>
            private void Add(Paragraph paragraph, bool isInTable)
            {
                var text = new StringBuilder(this.carried?.Text);
                this.carried = null;

                foreach (var child in paragraph.ChildElements)
                {
                    this.Append(child, text);
                }

                // An instruction ends in its own paragraph. One that does not is damaged, for instance because its
                // end was deleted, and would hide the rest of the document.
                this.fields.RemoveAll(isResult => !isResult);

                var id = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value ?? string.Empty;
                var read = new WordParagraph(KeyOf(this.styles.GetValueOrDefault(id, id)), text.ToString(), isInTable);
                var mark = paragraph.ParagraphProperties?.ParagraphMarkRunProperties;

                if (mark?.GetFirstChild<Deleted>() is not null || mark?.GetFirstChild<MoveFrom>() is not null)
                {
                    this.carried = read;
                }
                else
                {
                    this.Keep(read);
                }
            }

            /// <summary>Adds the text of an element.</summary>
            /// <param name="element">The element.</param>
            /// <param name="text">What to add it to.</param>
            private void Append(OpenXmlElement element, StringBuilder text)
            {
                if (IsGone(element))
                {
                    return;
                }

                switch (element)
                {
                    case Paragraph inner:
                        this.boxed.Enqueue(inner);
                        break;
                    case FieldChar field:
                        this.Follow(field);
                        break;
                    case OpenXmlLeafElement leaf:
                        text.Append(this.fields.TrueForAll(isResult => isResult) ? TextOf(leaf) : null);
                        break;
                    default:
                        foreach (var child in element.ChildElements)
                        {
                            this.Append(child, text);
                        }

                        break;
                }
            }

            /// <summary>Gives the text of an element without parts.</summary>
            /// <param name="element">The element.</param>
            /// <returns>The text, or <c>null</c> when it has none.</returns>
            private static string? TextOf(OpenXmlLeafElement element) => element switch
            {
                Text text => text.Text,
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
        }
    }
}
