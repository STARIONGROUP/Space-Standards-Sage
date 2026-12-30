// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// Finds the EARM exports on the page of ECSS that lists them. The only thing that dates an export is the name of its file.
    /// </summary>
    public static partial class EarmLinks
    {
        /// <summary>The host the exports are on. A link to another one is not followed.</summary>
        private const string Host = "ecss.nl";

        /// <summary>Finds the exports, and what looks like one but is on another site or has another kind of name.</summary>
        /// <param name="html">The page.</param>
        /// <param name="page">Its address, which a link can be relative to.</param>
        /// <returns>The exports, in the order of the page, and each address once.</returns>
        public static IReadOnlyList<EarmLink> Find(string html, Uri page)
        {
            ArgumentNullException.ThrowIfNull(html);
            ArgumentNullException.ThrowIfNull(page);

            return
            [
                .. Reference().Matches(html)
                    .Select(match => Uri.TryCreate(page, WebUtility.HtmlDecode(match.Groups["address"].Value), out var address) ? address : null)
                    .OfType<Uri>()
                    .Where(address => address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp)
                    .Select(address => (Address: address, FileName: FileNameOf(address)))
                    .Where(link => LikeExportName().IsMatch(link.FileName))
                    .Distinct()
                    .Select(link => new EarmLink(
                        link.Address,
                        link.FileName,
                        EditionOf(link.FileName),
                        IsOnSite(link.Address) && ExportName().IsMatch(link.FileName))),
            ];
        }

        /// <summary>Whether an address is on the website of ECSS itself, over a secure connection.</summary>
        /// <param name="address">The address.</param>
        /// <returns><c>true</c> when what it gives comes from ECSS.</returns>
        public static bool IsOnSite(Uri address)
        {
            ArgumentNullException.ThrowIfNull(address);

            return address.Scheme == Uri.UriSchemeHttps && address.Host == Host;
        }

        /// <summary>Gives the name of the file at an address.</summary>
        /// <param name="address">The address.</param>
        /// <returns>The name, without the escapes of an address.</returns>
        public static string FileNameOf(Uri address)
        {
            ArgumentNullException.ThrowIfNull(address);

            return Uri.UnescapeDataString(address.Segments[^1]);
        }

        /// <summary>
        /// Reads the edition from the name of an export, such as <c>EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx</c>. Some names
        /// have no day. Those are of the first of the month.
        /// </summary>
        /// <param name="fileName">The name.</param>
        /// <returns>The edition, or <c>null</c> when there is no date in the name.</returns>
        public static EditionId? EditionOf(string fileName)
        {
            ArgumentNullException.ThrowIfNull(fileName);

            var match = ExportDate().Match(fileName);

            if (!match.Success)
            {
                return null;
            }

            var month = Array.FindIndex(
                CultureInfo.InvariantCulture.DateTimeFormat.MonthNames,
                name => name.StartsWith(match.Groups["month"].Value, StringComparison.OrdinalIgnoreCase)) + 1;
            var day = match.Groups["day"].Success ? match.Groups["day"].Value : "1";

            // An unknown month is number 0, which is no date either.
            return EditionId.TryParse($"{EcssSource.BodyName}-{match.Groups["year"].Value}-{month:00}-{day.PadLeft(2, '0')}", out var edition)
                ? edition
                : null;
        }

        /// <summary>The address in a link.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("""\shref\s*=\s*(?<quote>["'])(?<address>.*?)\k<quote>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex Reference();

        /// <summary>The name of an export. It holds nothing that a file name of an export does not need.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\AEARM[\w .,()+-]*\.xlsx\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ExportName();

        /// <summary>The name of what can be an export: a workbook or an archive with EARM in its name.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"EARM.*\.(?:xls[a-z]?|ods|csv|zip|7z)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
        private static partial Regex LikeExportName();

        /// <summary>
        /// The date in the name of an export. What comes before the day can be a version, such as the <c>v1.0_</c> of
        /// <c>v1.0_Dec2024</c>, whose last digit is no day.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"(?:(?<![A-Za-z0-9.])(?<day>[0-9]{1,2})(?:st|nd|rd|th)?[ ._-]*)?(?<month>[A-Za-z]{3,9})[ ._-]*(?<year>20[0-9]{2})(?![0-9])", RegexOptions.CultureInvariant)]
        private static partial Regex ExportDate();
    }
}
