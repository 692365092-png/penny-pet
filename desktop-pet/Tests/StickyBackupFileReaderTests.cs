using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PennyPet.Tests
{
    [TestClass]
    public sealed class StickyBackupFileReaderTests
    {
        [TestMethod]
        public void ZipReadsDatasetFromNestedDirectoryWithoutExtractingFiles()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = CreateZip(directory,
                    ("data/sticky-notes.dat", Note("current")),
                    ("data/sticky-notes.dat.bak", Note("previous")),
                    ("__MACOSX/data/._sticky-notes.dat", "metadata"),
                    ("settings.ini", "unrelated"));

                var result = StickyBackupFileReader.Read(path);
                Assert.IsTrue(result.Succeeded, result.ErrorMessage);
                Assert.AreEqual("current", result.Notes.Single().Id);
                CollectionAssert.AreEqual(new[] { path },
                    Directory.GetFileSystemEntries(directory));
            });
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void DamagedBackupCanBeMergedWithoutAllowingFullRestore(bool zip)
        {
            WithTemporaryDirectory(directory =>
            {
                string backupName = "sticky-notes.dat.unreadable-20261124-164401.bak";
                string content = Note("one") + "\ninvalid row\n" + Note("two");
                string path = Path.Combine(directory, backupName);
                if (zip) path = CreateZip(directory, (backupName, content));
                else File.WriteAllText(path, content);

                var preview = StickyBackupFileReader.Read(path, recoverReadableNotes: true);
                Assert.IsTrue(preview.Succeeded, preview.ErrorMessage);
                CollectionAssert.AreEqual(new[] { "one", "two" },
                    preview.Notes.Select(note => note.Id).ToArray());
                Assert.AreEqual(1, preview.SkippedLineCount);
                Assert.IsFalse(StickyBackupFileReader.Read(path).Succeeded);
            });
        }

        [TestMethod]
        public void ZipWithSeveralDatasetsOrNoDatasetRequiresAnotherFile()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = CreateZip(directory,
                    ("one.pennysticky", Note("one")), ("two.dat", Note("two")));
                Assert.IsFalse(StickyBackupFileReader.Read(path).Succeeded);
                File.Delete(path);

                path = CreateZip(directory, ("settings.ini", "unrelated"));
                Assert.IsFalse(StickyBackupFileReader.Read(path).Succeeded);
            });
        }

        [TestMethod]
        public void RecoveryRejectsFutureSchemaEvenAlongsideReadableNotes()
        {
            WithTemporaryDirectory(directory =>
            {
                string path = CreateZip(directory,
                    ("sticky-notes.dat.bak", Note("one") + "\n" +
                        (StickyNoteCodec.CurrentVersion + 1) + "|future"));
                var result = StickyBackupFileReader.Read(path, recoverReadableNotes: true);
                Assert.IsFalse(result.Succeeded);
                Assert.AreEqual(0, result.Notes.Count);
            });
        }

        private static string Note(string id) =>
            StickyNoteCodec.SerializeLine(new StickyNoteData { Id = id });

        private static string CreateZip(string directory,
            params (string Name, string Content)[] files)
        {
            string path = Path.Combine(directory, "backup.zip");
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
                foreach (var file in files)
                    using (var writer = new StreamWriter(archive.CreateEntry(file.Name).Open()))
                        writer.Write(file.Content);
            return path;
        }

        private static void WithTemporaryDirectory(Action<string> test)
        {
            string directory = Path.Combine(Path.GetTempPath(),
                "PennyStickyBackupTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { test(directory); }
            finally
            {
                foreach (string file in Directory.EnumerateFiles(directory))
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }
    }
}
