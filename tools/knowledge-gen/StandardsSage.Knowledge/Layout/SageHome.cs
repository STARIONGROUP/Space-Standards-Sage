// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Layout
{
    using System;
    using System.IO;

    /// <summary>
    /// The one per-user folder every Standards Sage client on a machine shares: its <c>sources/</c>,
    /// <c>knowledge/</c> and <c>baselines/</c>.
    /// </summary>
    /// <remarks>
    /// It is the <see cref="EnvironmentVariable"/> folder when that is set, and otherwise
    /// <see cref="FolderName"/> under the per-user local application data folder: <c>%LOCALAPPDATA%</c>
    /// on Windows, <c>$XDG_DATA_HOME</c> or <c>~/.local/share</c> on Linux, and
    /// <c>~/Library/Application Support</c> on macOS.
    /// </remarks>
    public static class SageHome
    {
        /// <summary>The environment variable that moves the folder.</summary>
        public const string EnvironmentVariable = "STANDARDS_SAGE_HOME";

        /// <summary>The folder's name under the per-user local application data folder.</summary>
        public const string FolderName = "standards-sage";

        /// <summary>An absolute path on this platform, for the error that names a relative one.</summary>
        private static string Example =>
            OperatingSystem.IsWindows() ? @"C:\Users\me\standards-sage" : "/home/me/standards-sage";

        /// <summary>
        /// Resolves the folder that holds the sources and the knowledge: the first of
        /// <paramref name="explicitRoot"/>, the <see cref="EnvironmentVariable"/> folder, the checkout of
        /// this repository the program runs from, and the default location of the home folder.
        /// </summary>
        /// <param name="explicitRoot">The folder the caller named, or <c>null</c>.</param>
        /// <param name="findCheckout">Finds the checkout the program runs from; returns <c>null</c> when there is none.</param>
        /// <param name="getEnvironmentVariable">Reads an environment variable; <c>null</c> uses the process's own.</param>
        /// <param name="getFolderPath">Resolves a special folder to its path; <c>null</c> asks the system.</param>
        /// <returns>The folder. It may not exist yet.</returns>
        /// <exception cref="InvalidOperationException">
        /// The variable is needed and is not a usable absolute path, or the default location is needed and
        /// the system has no per-user local application data folder.
        /// </exception>
        public static DirectoryInfo ResolveRoot(
            DirectoryInfo? explicitRoot,
            Func<DirectoryInfo?> findCheckout,
            Func<string, string?>? getEnvironmentVariable = null,
            Func<Environment.SpecialFolder, string>? getFolderPath = null)
        {
            ArgumentNullException.ThrowIfNull(findCheckout);

            return explicitRoot
                   ?? Configured(getEnvironmentVariable)
                   ?? findCheckout()
                   ?? Resolve(getEnvironmentVariable, getFolderPath);
        }

        /// <summary>
        /// Resolves the home folder.
        /// </summary>
        /// <param name="getEnvironmentVariable">Reads an environment variable; <c>null</c> uses the process's own.</param>
        /// <param name="getFolderPath">Resolves a special folder to its path; <c>null</c> asks the system.</param>
        /// <returns>
        /// The <see cref="EnvironmentVariable"/> folder when it is set and not blank; otherwise
        /// <see cref="FolderName"/> under the per-user local application data folder. It may not exist yet.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="EnvironmentVariable"/> is a relative or invalid path, or it is not set and the system
        /// has no per-user local application data folder.
        /// </exception>
        public static DirectoryInfo Resolve(
            Func<string, string?>? getEnvironmentVariable = null,
            Func<Environment.SpecialFolder, string>? getFolderPath = null)
        {
            // Not verified: on a new Linux account ~/.local/share does not exist yet, and a verified
            // lookup would then answer that there is no such folder. It is created on the first write.
            getFolderPath ??= folder => Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

            if (Configured(getEnvironmentVariable) is { } configured)
            {
                return configured;
            }

            var data = getFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(data))
            {
                throw new InvalidOperationException(
                    $"this system has no per-user application data folder; set {EnvironmentVariable} to the "
                    + "folder Standards Sage should keep its knowledge in");
            }

            return new DirectoryInfo(Path.Combine(data, FolderName));
        }

        /// <summary>
        /// The home folder when <see cref="EnvironmentVariable"/> names it.
        /// </summary>
        /// <param name="getEnvironmentVariable">Reads an environment variable; <c>null</c> uses the process's own.</param>
        /// <remarks>
        /// The value must be an absolute path. A relative one would be resolved against each process's
        /// working directory, so two clients started from different folders would not share one home.
        /// </remarks>
        /// <returns>The folder, or <c>null</c> when the variable is not set or blank.</returns>
        /// <exception cref="InvalidOperationException">
        /// <see cref="EnvironmentVariable"/> is a relative path, or not a valid path at all.
        /// </exception>
        public static DirectoryInfo? Configured(Func<string, string?>? getEnvironmentVariable = null)
        {
            getEnvironmentVariable ??= Environment.GetEnvironmentVariable;

            var configured = getEnvironmentVariable(EnvironmentVariable)?.Trim();

            if (string.IsNullOrEmpty(configured))
            {
                return null;
            }

            if (!Path.IsPathFullyQualified(configured))
            {
                throw new InvalidOperationException(
                    $"{EnvironmentVariable} must be an absolute path, such as {Example}, but is '{configured}'");
            }

            try
            {
                return new DirectoryInfo(Path.GetFullPath(configured));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new InvalidOperationException($"{EnvironmentVariable} is not a valid folder: {exception.Message}", exception);
            }
        }
    }
}
