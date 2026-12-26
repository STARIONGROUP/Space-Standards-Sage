// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.IO;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Records;

    /// <content>
    /// What is installed.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>Tells which editions are installed, and what was generated for each.</summary>
        /// <returns>The editions.</returns>
        /// <exception cref="KnowledgeUnreadableException">The record of what is installed cannot be read.</exception>
        public StatusAnswer Status()
        {
            var manifest = this.Manifest();

            return new StatusAnswer(
            [
                .. manifest.Editions.Select(installed =>
                {
                    var edition = EditionId.Parse(installed.Edition);

                    return new EditionStatus
                    {
                        Edition = installed.Edition,
                        IsDefault = manifest.DefaultOf(edition.Body) == edition,
                        LicenceAcceptedOn = installed.LicenceAcceptedOn,
                        Source = installed.Source,
                        Artifacts =
                        [
                            new ArtifactStatus(RequirementsGenerator.ArtifactName, this.layout.Standards(edition).Exists),
                            new ArtifactStatus(WordReportGenerator.ArtifactName, this.layout.WordReport(edition).Exists),
                            new ArtifactStatus(SearchIndexGenerator.ArtifactName, this.layout.SearchIndex(edition).Exists),
                        ],
                        Totals = this.TotalsOf(this.layout.GenerationReport(edition)),
                    };
                }),
            ]);
        }

        /// <summary>Reads the totals of a generation report.</summary>
        /// <param name="report">The report.</param>
        /// <returns>The totals, or <c>null</c>: the status is what tells that something is missing, so it never fails on it.</returns>
        private GenerationCounts? TotalsOf(FileInfo report)
        {
            try
            {
                return report.Exists
                    ? this.documents.Get(
                        report,
                        RecordsJsonContext.Default.GenerationReport,
                        document => document.SchemaVersion == GenerationReport.CurrentSchemaVersion).Totals
                    : null;
            }
            catch (KnowledgeUnreadableException)
            {
                return null;
            }
        }
    }
}
