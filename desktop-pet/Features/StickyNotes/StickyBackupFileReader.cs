using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace PennyPet
{
    // Windows-only file boundary for B3. It reads and validates the whole
    // backup before returning any notes to the caller; it never touches the
    // live repository.
    internal static class StickyBackupFileReader
    {
        private const long MaximumArchiveBytes =
            2 * StickyNoteLimits.MaximumDataFileBytes + 1024 * 1024;

        internal static StickyImportValidationResult Read(string filePath,
            bool recoverReadableNotes = false)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(filePath))
                    return StickyImportValidationResult.Failure(
                        "请选择便利贴备份文件。");
                if (!File.Exists(filePath))
                    return StickyImportValidationResult.Failure(
                        "找不到所选的备份文件。");
                string extension = Path.GetExtension(filePath);
                using (FileStream input = File.OpenRead(filePath))
                {
                    if (String.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase))
                        return ReadArchive(input, recoverReadableNotes);
                    return ReadDataset(input, input.Length, recoverReadableNotes &&
                        String.Equals(extension, ".bak", StringComparison.OrdinalIgnoreCase));
                }
            }
            catch (Exception error)
            {
                ApplicationDiagnostics.ReportNonFatal(
                    "sticky-notes-backup-validate", error);
                return StickyImportValidationResult.Failure(
                    "这个备份无法读取。请确认文件完整后重试。");
            }
        }

        private static StickyImportValidationResult ReadArchive(Stream input,
            bool recoverReadableNotes)
        {
            if (input.Length > MaximumArchiveBytes)
                return StickyImportValidationResult.Failure("ZIP 备份文件过大。");

            using (var archive = new ZipArchive(input, ZipArchiveMode.Read))
            {
                var candidates = archive.Entries.Where(entry =>
                    IsDatasetEntry(entry.FullName.Replace('\\', '/'))).Take(3).ToList();
                if (candidates.Count == 0)
                    return StickyImportValidationResult.Failure(
                        "ZIP 中没有找到 Penny 便利贴数据文件。");
                if (candidates.Count == 1)
                    return ReadEntry(candidates[0], recoverReadableNotes);

                if (candidates.Count == 2)
                {
                    // A data file and its adjacent automatic backup are one dataset.
                    ZipArchiveEntry primary = candidates.FirstOrDefault(entry =>
                        candidates.Any(other => String.Equals(
                            entry.FullName.Replace('\\', '/') + ".bak",
                            other.FullName.Replace('\\', '/'),
                            StringComparison.OrdinalIgnoreCase)));
                    if (primary != null) return ReadEntry(primary, recoverReadableNotes);
                }
                return StickyImportValidationResult.Failure(
                    "ZIP 中有多份便利贴数据。请解压后选择要导入的那一份。");
            }
        }

        private static bool IsDatasetEntry(string path)
        {
            if (path.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase))
                return false;
            string name = path.Substring(path.LastIndexOf('/') + 1);
            if (name.StartsWith("._", StringComparison.Ordinal)) return false;
            return name.EndsWith(".pennysticky", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".dat.bak", StringComparison.OrdinalIgnoreCase) ||
                (name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) &&
                    (name.StartsWith("sticky-notes.dat.unreadable-", StringComparison.OrdinalIgnoreCase) ||
                     name.StartsWith("sticky-notes.dat.bak.unreadable-", StringComparison.OrdinalIgnoreCase)));
        }

        private static StickyImportValidationResult ReadEntry(ZipArchiveEntry entry,
            bool recoverReadableNotes)
        {
            using (Stream input = entry.Open())
                return ReadDataset(input, entry.Length, recoverReadableNotes);
        }

        private static StickyImportValidationResult ReadDataset(Stream input,
            long length, bool recoverReadableNotes)
        {
            if (length > StickyNoteLimits.MaximumDataFileBytes)
                return StickyImportValidationResult.Failure("便利贴备份数据过大。");

            // ZIP metadata is untrusted. Limit bytes before decoding a note.
            byte[] bytes = new byte[(int)length];
            int offset = 0;
            while (offset < bytes.Length)
            {
                int count = input.Read(bytes, offset, bytes.Length - offset);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
            if (input.ReadByte() != -1)
                throw new InvalidDataException("Backup data length does not match.");

            using (var data = new MemoryStream(bytes, writable: false))
            using (var reader = new StreamReader(data, new UTF8Encoding(false, true)))
                return StickyImportBackupValidator.Validate(ReadLines(reader),
                    recoverReadableNotes);
        }

        private static System.Collections.Generic.IEnumerable<string> ReadLines(
            StreamReader reader)
        {
            string line;
            while ((line = reader.ReadLine()) != null) yield return line;
        }
    }
}
