// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Prompts
{
    using System.ComponentModel;

    using ModelContextProtocol;
    using ModelContextProtocol.Server;

    /// <summary>
    /// The review procedure as a prompt, for a client that loads prompts but no skills.
    /// </summary>
    [McpServerPromptType]
    public sealed class ReviewPrompts
    {
        /// <summary>Prevents an instance: a static class cannot be registered.</summary>
        private ReviewPrompts()
        {
        }

        /// <summary>Asks for a review of a document or model against a standard.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="clauses">The clauses and annexes the review is limited to.</param>
        /// <param name="subject">What is reviewed.</param>
        /// <returns>The request, with the procedure.</returns>
        /// <exception cref="McpException"><paramref name="standard"/> is not given.</exception>
        [McpServerPrompt(Name = "conformance-review", Title = "Review against a standard")]
        [Description("Reviews a document, model or plan against every requirement of a standard, or of the clauses you name.")]
        public static string ConformanceReview(
            [Description("The standard, such as ECSS-E-ST-10-02C Rev.1.")] string standard,
            [Description("The clauses and annexes to review, such as: 5.2, A. The whole standard when left out.")] string? clauses = null,
            [Description("What to review: a file, a model, or a description of where it is.")] string? subject = null)
        {
            if (string.IsNullOrWhiteSpace(standard))
            {
                throw new McpException("The prompt needs the argument 'standard', such as ECSS-E-ST-10-02C Rev.1.");
            }

            var scope = string.IsNullOrWhiteSpace(clauses) ? "the whole standard" : $"these clauses and annexes: {clauses.Trim()}";
            var what = string.IsNullOrWhiteSpace(subject) ? "the material I give you; ask me for it if there is none" : subject.Trim();

            return $"""
                Review whether this conforms to {standard.Trim()}: {what}.
                The scope is {scope}.

                1. Find the standard with standardssage_standard, and tell me its issue and revision. If it is not
                   installed, or is superseded, say so and ask me before you go on.
                2. Fetch the checklist with standardssage_checklist: call it again with 'nextCursor' until that is
                   null. Do not judge from memory, and do not leave a requirement out.
                3. Give each requirement exactly one verdict:
                   - met: the evidence shows that it is met.
                   - partly-met: some of what it asks for is there; say what is missing.
                   - not-met: you searched the material, and the evidence is absent or contradicts it.
                   - cannot-tell: it cannot be judged from the material, such as a requirement on a process.
                   - not-applicable: only when I or the project say that it does not apply.
                   A recommendation that is not followed is not-met, but no nonconformance: list it apart from the
                   gaps. A permission is met whether it is used or not.
                4. With each verdict quote the requirement word for word with its number, and say where the evidence
                   is: the section, page, element or line. Keep your own explanation apart from the quotation.
                   For a requirement with a flag, say that the standard itself has to be read.
                5. Check the review with standardssage_verify, using the same scope, and correct what it finds. It
                   checks that nothing is missing or misquoted, not whether a verdict is right.
                6. End with how many requirements were in scope and how many got each verdict, the citation of the
                   standard and its copyright notice. Say that this is an assessment for an engineer to confirm.
                """;
        }
    }
}
