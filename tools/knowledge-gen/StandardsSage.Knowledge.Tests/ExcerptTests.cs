// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Search;

    /// <summary>
    /// Tests <see cref="Excerpt"/>.
    /// </summary>
    [TestFixture]
    public class ExcerptTests
    {
        private static readonly IReadOnlySet<string> Terms = Tokenizer.Terms("gizmo wibble").Select(term => term.Value).ToHashSet();

        [Test]
        public void A_short_text_is_given_whole()
        {
            Assert.That(Excerpt.Of(["The gizmo is blue."], Terms), Is.EqualTo("The gizmo is blue."));
        }

        [Test]
        public void The_text_or_note_with_the_most_terms_is_given()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Excerpt.Of(["The gizmo.", "NOTE A gizmo has a wibble."], Terms), Is.EqualTo("NOTE A gizmo has a wibble."));
                Assert.That(Excerpt.Of(["The gizmo.", "NOTE A wibble."], Terms), Is.EqualTo("The gizmo."), "the first when equal");
            });
        }

        [Test]
        public void A_long_text_is_cut_at_words_around_the_most_terms()
        {
            var filler = string.Join(' ', Enumerable.Repeat("filler", 100));
            var excerpt = Excerpt.Of([$"The gizmo. {filler} The wibble of the gizmo is here. {filler}"], Terms);

            Assert.Multiple(() =>
            {
                Assert.That(excerpt, Does.Contain("The wibble of the gizmo is here."));
                Assert.That(excerpt, Does.StartWith("[...] filler ").And.EndsWith(" filler [...]"));
                Assert.That(excerpt, Has.Length.LessThan(280));
            });
        }

        [Test]
        public void A_long_text_without_a_term_starts_at_its_beginning()
        {
            Assert.That(Excerpt.Of([$"Start {new string('x', 400)} end"], Terms), Does.StartWith("Start ").And.EndsWith(" [...]"));
        }
    }
}
