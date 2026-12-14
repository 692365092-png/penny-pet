using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PennyPet
{
    // Form supplies live runtime services; operation ownership stays here even
    // when the Sticky runtime has not yet been attached.
    internal interface IPetPersistenceHost
    {
        Form Window { get; }
        bool IsExiting { get; }
        PetSettings Settings { get; }
        StickyFeature Notes { get; }
        StickyWorkspace Workspace { get; }
        ReminderRuntime Reminders { get; }
        void SetMenuEnabled(bool enabled);
        void StopConversation();
        void ResumeConversation();
        void ResumeRuntimeComposition();
        void ShowBubble(string text);
        void CaptureLocationForSave();
        void FinishExitSequence();
        void StickyDatasetReplaced();
    }

    internal sealed class PetPersistenceCoordinator
    {
        private readonly IPetPersistenceHost _host;

        internal PetPersistenceCoordinator(IPetPersistenceHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        internal bool IsActive { get { return _persistenceOperation; } }

        private bool _persistenceOperation;
        private bool _persistenceOwnerEnabled;
        private bool _resumeRemindersAfterPersistence;

        private async Task<bool> PreparePersistenceOperationAsync(bool allowStoppedWorkspace = false)
        {
            if (_persistenceOperation || _host.IsExiting || _host.Window.IsDisposed) return false;
            _persistenceOperation = true;
            _persistenceOwnerEnabled = _host.Window.Enabled;
            _resumeRemindersAfterPersistence = _host.Reminders != null && _host.Reminders.IsRunning;
            Exception prepareError = null;
            try
            {
                _host.Window.Enabled = false;
                _host.SetMenuEnabled(false);
                _host.StopConversation();
                if (_host.Reminders != null) _host.Reminders.Stop();
                if (_host.Workspace == null) return true;
                StickyUiCommandResult prepared = await _host.Workspace.PreparePersistenceAsync(allowStoppedWorkspace);
                if (prepared != null && prepared.Status == StickyUiCommandStatus.Handled)
                    return true;
            }
            catch (Exception error)
            {
                prepareError = error;
                ApplicationDiagnostics.ReportNonFatal("persistence-prepare", error);
            }

            await ResumePersistenceOperationAsync();
            TryRelease("prepare-notice", delegate
            {
                _host.ShowBubble(prepareError == null
                    ? "请先结束便利贴输入或拖动，再重试。"
                    : "保存准备未完成，Penny 已恢复运行状态，请重试。");
            });
            return false;
        }

        private static void TryRelease(string stage, Action action)
        {
            if (action == null) return;
            try { action(); }
            catch (Exception error)
            {
                ApplicationDiagnostics.ReportNonFatal(
                    "persistence-release-" + (stage ?? "unknown"), error);
            }
        }

        private async Task ResumePersistenceOperationAsync()
        {
            try
            {
                if (_host.Workspace != null)
                    await _host.Workspace.PersistenceCommandAsync(
                        StickyUiCommand.ResumeAfterPersistence());
            }
            catch (Exception error)
            {
                ApplicationDiagnostics.ReportNonFatal(
                    "persistence-release-workspace", error);
            }
            finally
            {
                // Operation ownership must never survive a failed release callback.
                _persistenceOperation = false;
            }

            if (_host.Window.IsDisposed || _host.Window.Disposing) return;
            TryRelease("window", delegate
            {
                _host.Window.Enabled = _persistenceOwnerEnabled;
            });
            TryRelease("menu", delegate { _host.SetMenuEnabled(true); });
            if (!_host.IsExiting)
                TryRelease("conversation", _host.ResumeConversation);
            if (_host.Reminders != null && _resumeRemindersAfterPersistence &&
                !_host.IsExiting)
                TryRelease("reminders", _host.Reminders.Start);
            TryRelease("runtime-composition", _host.ResumeRuntimeComposition);
        }

        internal async void BeginExitSequence()
        {
            if (_host.IsExiting || _persistenceOperation) return;
            if (!await PreparePersistenceOperationAsync(true)) return;
            try
            {
                _host.CaptureLocationForSave();
                if (!await FlushPersistenceBeforeExit()) return;
                _host.FinishExitSequence();
            }
            catch (Exception error)
            {
                ApplicationDiagnostics.ReportNonFatal("persistence-exit", error);
                _host.ShowBubble("保存未完成，已取消退出，请重试。");
            }
            finally
            {
                if (!_host.IsExiting) await ResumePersistenceOperationAsync();
            }
        }

        private static async Task<PersistenceResult> WaitForSaveReceiptAsync(
            Task<PersistenceResult> receipt)
        {
            if (await Task.WhenAny(receipt, Task.Delay(TimeSpan.FromSeconds(5))) != receipt)
                return PersistenceResult.Failure(new TimeoutException(
                    "磁盘仍在写入。停止等待不会取消已排队的保存。"));
            return await receipt;
        }

        internal void PersistenceNoticeReceived(object sender,
            PersistenceNoticeEventArgs e)
        {
            if (_host.Window.IsDisposed || _host.Window.Disposing || _host.IsExiting || _persistenceOperation || e == null) return;
            if (e.Kind == PersistenceNoticeKind.Warning)
            {
                string dataName = String.IsNullOrEmpty(e.DataName)
                    ? "数据" : e.DataName;
                _host.ShowBubble(dataName +
                    "尚未保存，Penny 会自动重试。请暂时不要退出。");
                return;
            }
            _host.ShowBubble("未保存的数据已重新写入磁盘。");
        }

        private async Task<bool> FlushPersistenceBeforeExit()
        {
            bool notesResolved = _host.Notes == null;
            bool settingsResolved = false;
            Task<PersistenceResult> notesReceipt = null;
            Task<PersistenceResult> settingsReceipt = null;
            while (true)
            {
                if (!notesResolved && (notesReceipt == null || notesReceipt.IsCompleted))
                    notesReceipt = _host.Notes.SaveBarrierAsync();
                if (!settingsResolved && (settingsReceipt == null || settingsReceipt.IsCompleted))
                    settingsReceipt = _host.Settings.SaveBarrierAsync();
                PersistenceResult[] results = await Task.WhenAll(
                    notesResolved ? Task.FromResult(PersistenceResult.Success()) : WaitForSaveReceiptAsync(notesReceipt),
                    settingsResolved ? Task.FromResult(PersistenceResult.Success()) : WaitForSaveReceiptAsync(settingsReceipt));
                PersistenceResult noteResult = results[0];
                PersistenceResult settingsResult = results[1];

                if (!notesResolved && noteResult.Succeeded)
                    notesResolved = true;
                if (!settingsResolved && settingsResult.Succeeded)
                    settingsResolved = true;
                if (notesResolved && settingsResolved)
                    return true;

                if (!notesResolved && !noteResult.Succeeded)
                {
                    DialogResult noteChoice = MessageBox.Show(_host.Window,
                        "便利贴尚未写入磁盘。\n\n" + noteResult.ErrorMessage +
                        "\n\n选择“是”重试，选择“否”导出当前内容后继续处理" +
                        "其他未保存数据，选择“取消”返回程序。",
                        "Penny pet - 有未保存内容",
                        MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                    if (noteChoice == DialogResult.Yes) continue;
                    if (noteChoice == DialogResult.Cancel) return false;
                    if (!await ExportUnsavedStickyNotes()) return false;
                    notesResolved = true;
                }

                if (!settingsResolved && !settingsResult.Succeeded)
                {
                    DialogResult settingsChoice = MessageBox.Show(_host.Window,
                        "程序设置尚未写入磁盘。\n\n" +
                        settingsResult.ErrorMessage +
                        "\n\n选择“是”重试，选择“否”明确放弃本次设置变更并退出，" +
                        "选择“取消”返回程序。",
                        "Penny pet - 有未保存设置",
                        MessageBoxButtons.YesNoCancel,
                        MessageBoxIcon.Warning);
                    if (settingsChoice == DialogResult.Yes) continue;
                    if (settingsChoice == DialogResult.Cancel) return false;
                    settingsResolved = true;
                }

                if (notesResolved && settingsResolved)
                    return true;
            }
        }

        private async Task<bool> ExportUnsavedStickyNotes()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "导出未保存的便利贴";
                dialog.Filter = "Penny 便利贴备份 (*.dat)|*.dat|所有文件 (*.*)|*.*";
                dialog.FileName = "Penny-sticky-notes-emergency-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".dat";
                dialog.InitialDirectory = Environment.GetFolderPath(
                    Environment.SpecialFolder.DesktopDirectory);
                if (dialog.ShowDialog(_host.Window) != DialogResult.OK) return false;
                PersistenceResult result = await _host.Notes.ExportSnapshotAsync(dialog.FileName);
                if (result.Succeeded) return true;
                MessageBox.Show(_host.Window, "导出失败：" + result.ErrorMessage,
                    "Penny pet", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        internal async Task ExportStickyNotesBackup()
        {
            if (!await PreparePersistenceOperationAsync()) return;
            try
            {
                using (SaveFileDialog dialog = new SaveFileDialog())
                {
                    dialog.Title = "导出便利贴备份";
                    dialog.Filter = "Penny 便利贴备份 (*.pennysticky)|*.pennysticky|" +
                        "所有文件 (*.*)|*.*";
                    dialog.FileName = "Penny-Stickies-" +
                        DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".pennysticky";
                    dialog.InitialDirectory = Environment.GetFolderPath(
                        Environment.SpecialFolder.DesktopDirectory);
                    if (dialog.ShowDialog(_host.Window) != DialogResult.OK) return;

                    PersistenceResult result = await _host.Notes.ExportSnapshotAsync(dialog.FileName);
                    if (result.Succeeded)
                    {
                        _host.ShowBubble("已导出 " + _host.Notes.Count +
                            " 张便利贴。");
                        return;
                    }
                    MessageBox.Show(_host.Window, "导出失败：" + result.ErrorMessage,
                        "Penny pet", MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            finally { await ResumePersistenceOperationAsync(); }
        }

        internal async Task<StickyNotesImportPreview> PrepareStickyNotesImport()
        {
            if (_host.IsExiting || _host.Window.IsDisposed || _host.Window.Disposing) return null;
            using (OpenFileDialog dialog = CreateStickyBackupDialog("导入并合并便利贴"))
            {
                if (dialog.ShowDialog(_host.Window) != DialogResult.OK) return null;

                StickyImportValidationResult validation =
                    await Task.Run(() => StickyBackupFileReader.Read(dialog.FileName,
                        recoverReadableNotes: true));
                if (_host.IsExiting || _host.Window.IsDisposed || _host.Window.Disposing) return null;
                if (validation == null || !validation.Succeeded)
                {
                    ShowStickyImportFailure(BackupReadError(validation));
                    return null;
                }
                RememberStickyBackupDirectory(dialog.FileName);
                if (validation.Notes.Count == 0)
                {
                    _host.ShowBubble("备份中没有可导入的便利贴，当前内容没有修改。");
                    return null;
                }

                StickyImportMergeResult merge;
                try
                {
                    merge = StickyImportMergePlanner.Calculate(
                        _host.Notes.GetAll(), validation.Notes);
                }
                catch (Exception error)
                {
                    ApplicationDiagnostics.ReportNonFatal(
                        "sticky-notes-import-plan", error);
                    ShowStickyImportFailure("导入未完成。\n当前便利贴没有被修改。");
                    return null;
                }
                if (merge == null || merge.Actions == null ||
                    merge.Actions.Count == 0)
                {
                    _host.ShowBubble("备份中没有可导入的便利贴，当前内容没有修改。");
                    return null;
                }
                return new StickyNotesImportPreview(merge, validation.Notes,
                    validation.SkippedLineCount);
            }
        }

        internal async Task<bool> CommitStickyNotesImport(StickyNotesImportPreview preview)
        {
            if (preview == null || preview.Merge == null ||
                preview.ImportedNotes == null || preview.ImportedNotes.Count == 0)
                return false;

            if (!await PreparePersistenceOperationAsync()) return false;
            try
            {
                StickyImportMergeResult currentPlan;
                try
                {
                    currentPlan = StickyImportMergePlanner.Calculate(
                        _host.Notes.GetAll(), preview.ImportedNotes);
                }
                catch (Exception error)
                {
                    ApplicationDiagnostics.ReportNonFatal(
                        "sticky-notes-import-replan", error);
                    ShowStickyImportFailure("导入未完成。\n当前便利贴没有被修改。");
                    return false;
                }
                if (!ImportPlansMatch(preview.Merge, currentPlan))
                {
                    _host.ShowBubble("当前内容已变化，请重新导入。\n当前便利贴没有被修改。");
                    return false;
                }
                if (currentPlan.AddedCount == 0)
                {
                    _host.ShowBubble("备份中的便利贴都已存在，当前内容没有修改。");
                    return false;
                }

                PersistenceResult committed = await _host.Notes.CommitImportedMergeAsync(currentPlan);
                if (committed == null || !committed.Succeeded)
                {
                    ShowStickyImportFailure("导入未完成。\n当前便利贴没有被修改。");
                    return false;
                }

                _host.Workspace.ReloadImportedStickyRuntime(currentPlan);
                _host.ShowBubble(BuildStickyImportSummary(currentPlan));
                return true;
            }
            finally { await ResumePersistenceOperationAsync(); }
        }

        private static bool ImportPlansMatch(StickyImportMergeResult left,
            StickyImportMergeResult right)
        {
            if (left == null || right == null || left.Actions == null ||
                right.Actions == null || left.Actions.Count != right.Actions.Count)
                return false;
            for (int i = 0; i < left.Actions.Count; i++)
            {
                StickyImportAction a = left.Actions[i];
                StickyImportAction b = right.Actions[i];
                if (a == null || b == null || a.Kind != b.Kind ||
                    !String.Equals(a.ImportedNoteId, b.ImportedNoteId,
                        StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(a.ResultNoteId, b.ResultNoteId,
                        StringComparison.OrdinalIgnoreCase) ||
                    a.Added != b.Added) return false;
            }
            return true;
        }

        internal async void RestoreStickyNotesBackup()
        {
            if (_host.IsExiting || _persistenceOperation || _host.Window.IsDisposed || _host.Window.Disposing) return;
            using (OpenFileDialog dialog = CreateStickyBackupDialog("从备份完整恢复便利贴"))
            {
                if (dialog.ShowDialog(_host.Window) != DialogResult.OK) return;

                StickyImportValidationResult validation =
                    await Task.Run(() => StickyBackupFileReader.Read(dialog.FileName));
                if (_host.IsExiting || _persistenceOperation || _host.Window.IsDisposed || _host.Window.Disposing) return;
                if (validation == null || !validation.Succeeded)
                {
                    ShowStickyImportFailure(BackupReadError(validation) +
                        "\n可以在便利贴管理中使用「导入」尝试恢复可读内容。");
                    return;
                }
                RememberStickyBackupDirectory(dialog.FileName);
                string warning = validation.Notes.Count == 0
                    ? "这个备份为空，完整恢复会清空当前全部便利贴。"
                    : "完整恢复会替换当前全部便利贴，并先保留一份当前内容。";
                if (MessageBox.Show(_host.Window, warning + "\n\n确定继续吗？",
                    "从备份完整恢复", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning) != DialogResult.Yes) return;

                await BeginFullStickyRestore(validation.Notes);
            }
        }

        private OpenFileDialog CreateStickyBackupDialog(string title)
        {
            string directory = _host.Settings.StickyBackupDirectory;
            if (!Directory.Exists(directory))
            {
                string recoveryPath = _host.Notes.RecoveryBackupPath;
                directory = File.Exists(recoveryPath)
                    ? Path.GetDirectoryName(recoveryPath)
                    : WindowsDataPaths.PennyPetDirectory;
            }
            return new OpenFileDialog
            {
                Title = title,
                Filter = "Penny 便利贴备份 (*.pennysticky;*.dat;*.bak;*.zip)|" +
                    "*.pennysticky;*.dat;*.bak;*.zip|所有文件 (*.*)|*.*",
                InitialDirectory = Directory.Exists(directory)
                    ? directory
                    : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            };
        }

        private void RememberStickyBackupDirectory(string filePath)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (String.Equals(directory, _host.Settings.StickyBackupDirectory,
                StringComparison.OrdinalIgnoreCase)) return;
            _host.Settings.StickyBackupDirectory = directory;
            _host.Settings.SaveIfChangedAsync();
        }

        private static string BackupReadError(StickyImportValidationResult result)
        {
            string message = result == null || String.IsNullOrEmpty(result.ErrorMessage)
                ? "这个备份无法读取。"
                : result.ErrorMessage;
            return message + "\n当前便利贴没有被修改。";
        }

        private async Task BeginFullStickyRestore(List<StickyNoteData> restoredSnapshot)
        {
            if (!await PreparePersistenceOperationAsync()) return;
            try
            {
                PersistenceResult committed = await _host.Notes.CommitFullRestoreAsync(restoredSnapshot);
                if (!committed.Succeeded)
                {
                    ShowStickyImportFailure("恢复未完成。\n当前便利贴没有被修改。");
                    return;
                }
                _host.Workspace.InvalidateStartupStickyRestores();
                _host.StickyDatasetReplaced();
                // Notes have committed. Settings are a separate durable file;
                // report that boundary instead of claiming a multi-file transaction.
                _host.Reminders.ReconcileNoteLinks();
                PersistenceResult settings = await WaitForSaveReceiptAsync(_host.Settings.SaveBarrierAsync());
                StickyUiCommandResult closed = await _host.Workspace.RetirePersistenceWindowsAsync();
                if (closed == null || closed.Status != StickyUiCommandStatus.Handled)
                {
                    ShowStickyImportFailure("便利贴文件已恢复，但窗口刷新失败，请重启 Penny。");
                    return;
                }
                _host.Workspace.ReloadAllHostedStickyRuntime();
                if (!settings.Succeeded)
                    ShowStickyImportFailure("便利贴已恢复；提醒设置尚未保存，将自动重试。请勿重复导入。");
                else _host.ShowBubble("完整恢复完成，共 " + restoredSnapshot.Count + " 张便利贴。");
            }
            finally { await ResumePersistenceOperationAsync(); }
        }

        private void ShowStickyImportFailure(string message)
        {
            MessageBox.Show(_host.Window,
                (message ?? "导入未完成。\n当前便利贴没有被修改。").Trim() +
                "\n\n" +
                "请把下面的诊断文件发给作者：\n" +
                ApplicationDiagnostics.LogFilePath,
                "Penny pet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string BuildStickyImportSummary(
            StickyImportMergeResult merge)
        {
            return "导入完成：新增 " + merge.AddedCount + " 张；相同版本跳过 " +
                merge.SkippedIdenticalCount + " 张；不同版本保留副本 " +
                merge.ConflictCount + " 张。";
        }
    }
}
