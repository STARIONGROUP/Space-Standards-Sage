// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Query;

    [TestFixture]
    public class DefinedTermTests
    {
        [TestCase("single gizmo upset (SGU)", "single gizmo upset")]
        [TestCase("single gizmo upset (SGU)", "SGU")]
        [TestCase("single gizmo upset (SGU)", "SGUs")]
        [TestCase("single gizmo upset (SGU)", "Single Gizmo Upsets")]
        [TestCase("single gizmo upset (SGU)", "single gizmo upset (SGU)")]
        [TestCase("single gizmo upset", "single gizmo upset (SGU)")]
        [TestCase("gizmo ratio, R_x", "gizmo ratio")]
        [TestCase("gizmo ratio, R_x", "Rx")]
        [TestCase("wobble, to", "wobble")]
        [TestCase("gizmo part list GPL", "gizmo part list")]
        [TestCase("gizmo part list GPL", "GPL")]
        [TestCase("(quasi) static wibble", "static wibble")]
        [TestCase("(quasi) static wibble", "quasi static wibble")]
        [TestCase("(first) wobble date:", "wobble date")]
        [TestCase("on\u2011board gizmo", "On-board  gizmo")]
        [TestCase("acceptance of (gizmo)", "acceptance of gizmo")]
        [TestCase("wobble factor (j_wob)", "j_wob")]
        [TestCase("wobble factor (α)", "α")]
        [TestCase("wobble temperature (T60)", "T60")]
        [TestCase("wobble allowable (A-value)", "A-value")]
        [TestCase("wobble allowance (ej)", "ej")]
        [TestCase("on-board gizmo", "onboard gizmo")]
        [TestCase("gizmo behaviour", "gizmo behavior")]
        [TestCase("D₁₀ value", "D10 value")]
        public void A_term_is_found_by_the_names_people_use(string printed, string asked)
        {
            Assert.That(DefinedTerm.Find([printed, "frobnicator"], term => term, asked), Is.EqualTo(new[] { printed }));
        }

        [TestCase("contaminant", "contamination")]
        [TestCase("operation", "operator")]
        [TestCase("primary cell or battery", "battery")]
        [TestCase("failure mode, effects and criticality analysis (FMECA)", "failure mode")]
        [TestCase("wobble, to", "to")]
        [TestCase("assembled PCB", "assembled")]
        [TestCase("acceptance of (gizmo)", "gizmo")]
        [TestCase("acceptance of (Gizmo)", "gizmos")]
        [TestCase("wobble test (whole gizmo)", "whole gizmo")]
        [TestCase("acceptance", "test (acceptance)")]
        [TestCase("acceptance", "test (Acceptance)")]
        [TestCase("gizmo lid", "gizmo")]
        [TestCase("gizmo", "...")]
        public void Another_term_is_not_taken_for_it(string printed, string asked)
        {
            Assert.That(DefinedTerm.Find([printed], term => term, asked), Is.Empty);
        }

        [Test]
        public void The_same_name_goes_before_another_form_of_it()
        {
            string[] terms = ["gizmo", "gizmos", "Gizmo (G)"];

            Assert.Multiple(() =>
            {
                Assert.That(DefinedTerm.Find(terms, term => term, "Gizmos"), Is.EqualTo(new[] { "gizmos" }));
                Assert.That(DefinedTerm.Find(terms, term => term, "gizmo"), Is.EqualTo(new[] { "gizmo", "Gizmo (G)" }));
            });
        }

        [Test]
        public void What_is_near_is_suggested_in_order()
        {
            string[] terms = ["wibble", "lid of a gizmo", "gizmo lid (GL)", "gizmo lib", "lid", "Wibble", "round lid"];

            Assert.Multiple(() =>
            {
                Assert.That(NearMatches.Terms(terms, "gizmo lid"), Is.EqualTo(new[] { "gizmo lid (GL)", "lid of a gizmo", "gizmo lib", "lid", "round lid" }));
                Assert.That(NearMatches.Terms(terms, "wible"), Is.EqualTo(new[] { "wibble" }), "each once");
                Assert.That(NearMatches.Terms(["steady wobble (lasting wobble)"], "lasting wobble"), Has.Count.EqualTo(1), "a synonym in brackets");
                Assert.That(NearMatches.Terms(terms, "li"), Is.Empty, "a short term is near to too much");
                Assert.That(NearMatches.Terms(Enumerable.Range(1, 30).Select(number => $"gizmo {number}"), "gizmo"), Has.Count.EqualTo(10));
            });
        }
    }
}
