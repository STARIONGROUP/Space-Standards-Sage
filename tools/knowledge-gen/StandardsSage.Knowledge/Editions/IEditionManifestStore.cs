// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System.IO;

    /// <summary>
    /// Reads and writes the edition manifest of the home folder.
    /// </summary>
    public interface IEditionManifestStore
    {
        /// <summary>
        /// Reads the manifest. It is read afresh on every call, since another process can have changed it.
        /// </summary>
        /// <returns>The manifest; <see cref="EditionManifest.Empty"/> when there is no file yet.</returns>
        /// <exception cref="InvalidDataException">The file is not a valid manifest.</exception>
        EditionManifest Read();

        /// <summary>
        /// Writes the manifest, creating the folder when needed. A reader in another process sees the old
        /// manifest or the new one, never part of one.
        /// </summary>
        /// <param name="manifest">The manifest.</param>
        void Write(EditionManifest manifest);
    }
}
