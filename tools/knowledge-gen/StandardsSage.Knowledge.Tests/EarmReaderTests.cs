// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="EarmReader"/> on synthetic workbooks.
    /// </summary>
    [TestFixture]
    public class EarmReaderTests
    {
        private readonly EarmReader reader = new();

        private DirectoryInfo workspace = null!;

        private string FilePath => Path.Combine(this.workspace.FullName, "export.xlsx");

        [SetUp]
        public void SetUp() =>
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-earm-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [TestCase(false)]
        [TestCase(true)]
        public void Every_column_of_a_row_is_read_with_its_text_unchanged(bool inline)
        {
            const string text = " The gizmo\u00a0is blue,\n\ton\u00adboard & <new> ";
            var file = new SyntheticEarm { Inline = inline }
                .DataSheet("Current", SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "A.2.1<5.2>a", "ECSS-X-ST-10_0001", text, "NOTE 1 One."))
                .DataSheet("Superseded")
                .Save(this.FilePath);

            Assert.That(this.reader.Read(file).Single(), Is.EqualTo(new EarmRow
            {
                Sheet = "Current",
                RowNumber = 3,
                Status = EarmStatus.Current,
                Standard = "ECSS-X-ST-10C Rev.1",
                Number = "A.2.1<5.2>a",
                Type = "Requirement",
                SourceId = "ECSS-X-ST-10_0001",
                Version = "1",
                ChangeStatus = "Created",
                Text = text,
                Notes = "NOTE 1 One.",
            }));
        }

        [Test]
        public void The_data_sheets_are_found_by_their_header_whatever_they_are_called()
        {
            var file = new SyntheticEarm()
                .DataSheet("DOORS v.1.0 Superseded_Nov2025", Superseded("Red gizmo."))
                .Sheet("List of Current modules", ["Modules"], ["ECSS-X-ST-10C Rev.1"])
                .DataSheet("Sheet1", Current("Blue gizmo."))
                .Save(this.FilePath);

            Assert.That(
                this.reader.Read(file).Select(row => (row.Sheet, row.Status, row.Text)),
                Is.EqualTo(new[]
                {
                    ("DOORS v.1.0 Superseded_Nov2025", EarmStatus.Superseded, "Red gizmo."),
                    ("Sheet1", EarmStatus.Current, "Blue gizmo."),
                }));
        }

        [Test]
        public void Current_and_superseded_standards_can_be_on_one_sheet()
        {
            var file = new SyntheticEarm()
                .Sheet("Change log", ["Changes"], [], [], SyntheticEarm.Headers, Current("Green gizmo."))
                .DataSheet("DOORS v0.9 extract", Superseded("Red gizmo."), Current("Blue gizmo."))
                .Save(this.FilePath);

            Assert.That(
                this.reader.Read(file).Select(row => (row.Status, row.Text)),
                Is.EqualTo(new[] { (EarmStatus.Superseded, "Red gizmo."), (EarmStatus.Current, "Blue gizmo.") }));
        }

        [TestCase(null)]
        [TestCase("ECSS - Draft v1.0")]
        public void A_row_that_does_not_say_whether_its_standard_is_current_is_refused(string? project)
        {
            var file = new SyntheticEarm()
                .DataSheet(
                    "Data",
                    Current("Blue gizmo."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1b", "ECSS-X-ST-10_0002", "Red gizmo.", project: project))
                .Save(this.FilePath);

            Assert.That(
                () => this.reader.Read(file).Count(),
                Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("row 4 of sheet 'Data'"));
        }

        [Test]
        public void Columns_are_found_by_their_header_wherever_they_are()
        {
            var headers = SyntheticEarm.Headers.Reverse().Select(header => header.Replace(" ", " \n")).ToArray();
            var cells = SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "ECSS-X-ST-10_0001", "Blue gizmo.").Reverse().ToArray();
            var file = new SyntheticEarm()
                .Sheet("Current", ["EARM"], headers, cells)
                .DataSheet("Superseded")
                .Save(this.FilePath);

            var row = this.reader.Read(file).Single();

            Assert.That((row.Standard, row.Number, row.Text), Is.EqualTo(("ECSS-X-ST-10C", "5.1a", "Blue gizmo.")));
        }

        [Test]
        public void An_incomplete_row_is_kept_and_an_empty_one_is_not_and_the_row_numbers_stay_those_of_the_sheet()
        {
            var file = new SyntheticEarm()
                .DataSheet(
                    "Current",
                    SyntheticEarm.Row("ECSS-X-ST-10C", null, "ECSS-X-ST-10_0001", null),
                    [],
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1b", "ECSS-X-ST-10_0002", "Blue gizmo."))
                .DataSheet("Superseded")
                .Save(this.FilePath);

            var rows = this.reader.Read(file).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(rows.Select(row => row.RowNumber), Is.EqualTo(new[] { 3, 5 }));
                Assert.That(rows[0].Number, Is.Null);
                Assert.That(rows[0].Text, Is.Null);
            });
        }

        [Test]
        public void A_workbook_open_in_another_program_is_read()
        {
            var file = SyntheticEarm.Small().Save(this.FilePath);
            using var other = new FileStream(file.FullName, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

            Assert.That(this.reader.Read(file).Count(), Is.EqualTo(2));
        }

        [Test]
        public void A_workbook_without_a_data_sheet_is_refused_with_the_sheets_there_are()
        {
            var file = new SyntheticEarm().Sheet("Remarks").Sheet("Other", ["EARM"], ["Type"]).Save(this.FilePath);

            this.Refused(file, "'Remarks'", "'Other'");
        }

        [Test]
        public void A_missing_column_is_named_with_its_sheet()
        {
            var headers = SyntheticEarm.Headers.Select(header => header == "IE PUID" ? "Identifier" : header).ToArray();
            var file = new SyntheticEarm()
                .DataSheet("Current")
                .Sheet("Superseded", ["EARM"], headers)
                .Save(this.FilePath);

            this.Refused(file, "'Superseded'", "'IE PUID'");
        }

        [Test]
        public void A_header_on_another_row_is_refused()
        {
            var file = new SyntheticEarm()
                .Sheet("Current", SyntheticEarm.Headers)
                .Save(this.FilePath);

            this.Refused(file, "'Current'", "row 2");
        }

        [Test]
        public void A_file_that_is_not_a_workbook_is_refused_by_name()
        {
            File.WriteAllText(this.FilePath, "not a workbook");

            this.Refused(new FileInfo(this.FilePath), "export.xlsx");
        }

        private static IReadOnlyList<string?> Current(string text) =>
            SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "ECSS-X-ST-10_0001", text);

        private static IReadOnlyList<string?> Superseded(string text) =>
            SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "ECSS-X-ST-10_0001", text, project: "ECSS - Superseded v0.9");

        /// <summary>Asserts that both the check and the read refuse a file, for a reason that names these things.</summary>
        private void Refused(FileInfo file, params string[] named)
        {
            foreach (var refused in new Action[] { () => this.reader.Check(file), () => this.reader.Read(file).Count() })
            {
                var message = Assert.Throws<SourceRefusedException>(() => refused())!.Message;

                Assert.That(named.Where(name => !message.Contains(name, StringComparison.Ordinal)), Is.Empty, message);
            }
        }
    }
}
