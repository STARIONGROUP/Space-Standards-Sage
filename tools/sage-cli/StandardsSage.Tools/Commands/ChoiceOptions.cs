// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.Collections.Generic;
    using System.CommandLine;
    using System.CommandLine.Parsing;
    using System.Linq;
    using System.Reflection;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Options that take one of a few names: those the JSON answers use, such as <c>means-of-compliance</c>,
    /// so a value can be copied from an answer into a question.
    /// </summary>
    internal static class ChoiceOptions
    {
        /// <summary>Makes an option that takes one name.</summary>
        /// <typeparam name="T">What the names stand for.</typeparam>
        /// <param name="name">The name of the option.</param>
        /// <param name="description">What it is for.</param>
        /// <returns>The option.</returns>
        public static Option<T?> One<T>(string name, string description)
            where T : struct, Enum => new(name)
            {
                Description = description,
                HelpName = string.Join('|', Names<T>().Keys),
                CustomParser = result => Parse<T>(result) is [var only] ? only : null,
            };

        /// <summary>Makes an option that can be repeated.</summary>
        /// <typeparam name="T">What the names stand for.</typeparam>
        /// <param name="name">The name of the option.</param>
        /// <param name="description">What it is for.</param>
        /// <returns>The option.</returns>
        public static Option<T[]> Many<T>(string name, string description)
            where T : struct, Enum => new(name)
            {
                Description = description,
                HelpName = string.Join('|', Names<T>().Keys),
                CustomParser = result => [.. Parse<T>(result)],
            };

        /// <summary>Reads the names that were typed.</summary>
        /// <typeparam name="T">What the names stand for.</typeparam>
        /// <param name="result">What was typed; it gets an error for a name there is not.</param>
        /// <returns>What the names stand for, without the wrong ones.</returns>
        private static List<T> Parse<T>(ArgumentResult result)
            where T : struct, Enum
        {
            var names = Names<T>();
            var values = new List<T>();

            foreach (var typed in result.Tokens.Select(token => token.Value))
            {
                if (names.TryGetValue(typed, out var value))
                {
                    values.Add(value);
                }
                else
                {
                    result.AddError($"'{typed}' is none of {string.Join(", ", names.Keys)}.");
                }
            }

            return values;
        }

        /// <summary>Gets the names, as they are in JSON.</summary>
        /// <typeparam name="T">What the names stand for.</typeparam>
        /// <returns>The names, in the order they are declared, whatever the case of their letters.</returns>
        private static Dictionary<string, T> Names<T>()
            where T : struct, Enum => typeof(T)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .ToDictionary(
                    field => field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? field.Name,
                    field => (T)field.GetValue(null)!,
                    StringComparer.OrdinalIgnoreCase);
    }
}
