// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// Tests <see cref="SageHome"/>.
    /// </summary>
    [TestFixture]
    public class SageHomeTests
    {
        private static readonly string Data = Path.Combine(Path.GetTempPath(), "standards-sage-data");

        [Test]
        public void STANDARDS_SAGE_HOME_names_the_folder_as_a_full_path()
        {
            var configured = Path.Combine(Path.GetTempPath(), "somewhere", "standards-sage-home");

            var home = SageHome.Resolve(Variable(configured), _ => Data);

            Assert.That(home.FullName, Is.EqualTo(Path.GetFullPath(configured)));
        }

        [Test]
        [TestCase("relative-home")]
        [TestCase(" relative-home ")]
        [TestCase("./home")]
        [TestCase("~/standards-sage")]
        [TestCase(@"\standards-sage")]
        [TestCase("C:standards-sage")]
        public void A_relative_STANDARDS_SAGE_HOME_is_refused_so_every_client_shares_one_folder(string configured)
        {
            Assert.That(
                () => SageHome.Resolve(Variable(configured), _ => Data),
                Throws.InvalidOperationException.With.Message.Contains("STANDARDS_SAGE_HOME must be an absolute path")
                    .And.Message.Contains(configured.Trim()));
        }

        [Test]
        public void An_invalid_STANDARDS_SAGE_HOME_says_it_is_not_a_valid_folder()
        {
            var configured = Path.Combine(Path.GetTempPath(), "sa\0ge");

            Assert.That(
                () => SageHome.Resolve(Variable(configured), _ => Data),
                Throws.InvalidOperationException.With.Message.Contains("STANDARDS_SAGE_HOME is not a valid folder"));
        }

        [Test]
        public void An_absolute_STANDARDS_SAGE_HOME_is_trimmed()
        {
            var configured = Path.Combine(Path.GetTempPath(), "standards-sage-home");

            Assert.That(SageHome.Resolve(Variable($"  {configured}  "), _ => Data).FullName, Is.EqualTo(Path.GetFullPath(configured)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Without_STANDARDS_SAGE_HOME_it_is_standards_sage_in_the_per_user_local_data_folder(string? configured)
        {
            Environment.SpecialFolder? asked = null;

            var home = SageHome.Resolve(Variable(configured), folder =>
            {
                asked = folder;
                return Data;
            });

            Assert.Multiple(() =>
            {
                Assert.That(asked, Is.EqualTo(Environment.SpecialFolder.LocalApplicationData));
                Assert.That(home.FullName, Is.EqualTo(Path.Combine(Data, "standards-sage")));
            });
        }

        [Test]
        public void Without_STANDARDS_SAGE_HOME_or_a_local_data_folder_it_says_to_set_STANDARDS_SAGE_HOME()
        {
            Assert.That(
                () => SageHome.Resolve(Variable(null), _ => string.Empty),
                Throws.InvalidOperationException.With.Message.Contains("STANDARDS_SAGE_HOME"));
        }

        [Test]
        public void Only_STANDARDS_SAGE_HOME_is_read()
        {
            string? read = null;

            SageHome.Resolve(name =>
            {
                read = name;
                return null;
            }, _ => Data);

            Assert.That(read, Is.EqualTo("STANDARDS_SAGE_HOME"));
        }

        [Test]
        public void Configured_names_the_folder_only_when_STANDARDS_SAGE_HOME_is_set()
        {
            var configured = Path.Combine(Path.GetTempPath(), "standards-sage-home");

            Assert.Multiple(() =>
            {
                Assert.That(SageHome.Configured(Variable(configured))?.FullName, Is.EqualTo(Path.GetFullPath(configured)));
                Assert.That(SageHome.Configured(Variable(null)), Is.Null);
                Assert.That(SageHome.Configured(Variable("  ")), Is.Null);
            });
        }

        [Test]
        public void The_root_is_the_first_of_the_explicit_one_the_variable_the_checkout_and_the_default()
        {
            var given = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "given"));
            var configured = Path.Combine(Path.GetTempPath(), "configured");
            var checkout = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "checkout"));

            Assert.Multiple(() =>
            {
                Assert.That(
                    SageHome.ResolveRoot(given, () => checkout, Variable(configured), _ => Data).FullName,
                    Is.EqualTo(given.FullName));
                Assert.That(
                    SageHome.ResolveRoot(null, () => checkout, Variable(configured), _ => Data).FullName,
                    Is.EqualTo(Path.GetFullPath(configured)));
                Assert.That(
                    SageHome.ResolveRoot(null, () => checkout, Variable(null), _ => Data).FullName,
                    Is.EqualTo(checkout.FullName));
                Assert.That(
                    SageHome.ResolveRoot(null, () => null, Variable(null), _ => Data).FullName,
                    Is.EqualTo(Path.Combine(Data, "standards-sage")));
            });
        }

        [Test]
        public void An_explicit_root_is_used_even_when_the_variable_is_not_usable()
        {
            var given = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "given"));

            Assert.That(
                SageHome.ResolveRoot(given, () => null, Variable("relative"), _ => Data).FullName,
                Is.EqualTo(given.FullName));
        }

        private static Func<string, string?> Variable(string? value) =>
            name => name == SageHome.EnvironmentVariable ? value : null;
    }
}
