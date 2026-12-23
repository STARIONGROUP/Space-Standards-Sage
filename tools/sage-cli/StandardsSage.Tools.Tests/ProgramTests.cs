// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Tests
{
    using System.Threading.Tasks;

    using StandardsSage.Tools;
    
    using NUnit.Framework;

    /// <summary>
    /// Tests the command line the tool exposes.
    /// </summary>
    [TestFixture]
    public class ProgramTests
    {
        [Test]
        public async Task Version_option_succeeds()
        {
            Assert.That(await Program.Main(["--version"]), Is.Zero);
        }

        [Test]
        public void Unknown_command_is_a_parse_error()
        {
            var result = Program.BuildRootCommand().Parse(["no-such-command"]);

            Assert.That(result.Errors, Is.Not.Empty);
        }
    }
}
