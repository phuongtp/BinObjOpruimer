using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BinObjOpruimer
{
    public sealed class FolderRow
    {
        public bool Selected { get; set; } = true;
        public string Path { get; set; }
        public string Status { get; set; } = "Gevonden";
    }

    public sealed class MainForm : Form
    {
        private readonly TextBox rootBox = new TextBox { Dock = DockStyle.Fill };
        private readonly CheckBox bin = new CheckBox { Text = "bin", Checked = true, AutoSize = true };
        private readonly CheckBox obj = new CheckBox { Text = "obj", Checked = true, AutoSize = true };
        private readonly CheckBox nodeModules = new CheckBox { Text = "node_modules", Checked = false, AutoSize = true };
        private readonly Button browse = new Button { Text = "Bladeren…", AutoSize = true };
        private readonly Button scan = new Button { Text = "Doorzoeken", AutoSize = true };
        private readonly Button all = new Button { Text = "Alles selecteren", AutoSize = true };
        private readonly Button none = new Button { Text = "Selectie wissen", AutoSize = true };
        private readonly Button remove = new Button { Text = "Naar Prullenbak", AutoSize = true };
        private readonly Button cancel = new Button { Text = "Annuleren", AutoSize = true, Enabled = false };
        private readonly ProgressBar animation = new ProgressBar { Width = 160, Height = 22, Style = ProgressBarStyle.Marquee, Visible = false, MarqueeAnimationSpeed = 0 };
        // private readonly Label summary = new Label { Dock = DockStyle.Fill, Text = "Kies een hoofdmap.", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label summary = new BufferedLabel { Dock = DockStyle.Fill, Text = "Kies een hoofdmap.", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label current = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly DataGridView grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false };
        private readonly TextBox log = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false };
        private readonly BindingList<FolderRow> rows = new BindingList<FolderRow>();
        private readonly ConcurrentQueue<string> found = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<string> errors = new ConcurrentQueue<string>();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
        private CancellationTokenSource cancellation;
        private string searchedRoot, currentPath;
        private int visitedCount, errorCount, shownErrors;
        private bool busy, scanning;

        public MainForm()
        {
            // Init Labels:
            current.AutoSize = false;
            current.AutoEllipsis = true;
            current.Height = 24;
            // Behoud of stel een passende Width of Dock in.

            summary.AutoSize = false;
            summary.Height = 24;
            // Behoud of stel een passende Width of Dock in.


            Text = "Bin en Obj Opruimer — .NET Framework 4.8";
            Size = new Size(1100, 750); MinimumSize = new Size(850, 600);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(8) };
            foreach (int height in new[] { 38, 38, 42 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            Controls.Add(layout);
            var folderLine = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            folderLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
            folderLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            folderLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            folderLine.Controls.Add(new Label { Text = "Hoofdmap", AutoSize = true }, 0, 0);
            folderLine.Controls.Add(rootBox, 1, 0); folderLine.Controls.Add(browse, 2, 0);
            layout.Controls.Add(folderLine, 0, 0);
            var options = new FlowLayoutPanel { Dock = DockStyle.Fill };
            options.Controls.AddRange(new Control[] { new Label { Text = "Zoek mappen:", AutoSize = true }, bin, obj, nodeModules,
                new Label { Text = "Inclusief alle submappen. Controleer de selectie vóór verwijderen.", AutoSize = true } });
            layout.Controls.Add(options, 0, 1);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
            actions.Controls.AddRange(new Control[] { scan, all, none, remove, cancel, animation });
            layout.Controls.Add(actions, 0, 2);
            grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "Selected", HeaderText = "Kiezen", Width = 55 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Path", HeaderText = "Map (inclusief inhoud)", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", Width = 300, ReadOnly = true });
            grid.DataSource = rows; layout.Controls.Add(grid, 0, 3);
            layout.Controls.Add(summary, 0, 4); layout.Controls.Add(current, 0, 5); layout.Controls.Add(log, 0, 6);
            browse.Click += (s, e) => { using (var dialog = new FolderBrowserDialog { SelectedPath = rootBox.Text }) if (dialog.ShowDialog(this) == DialogResult.OK) rootBox.Text = dialog.SelectedPath; };
            scan.Click += async (s, e) => await ScanAsync();
            remove.Click += async (s, e) => await RemoveAsync();
            all.Click += (s, e) => SelectAll(true); none.Click += (s, e) => SelectAll(false);
            cancel.Click += (s, e) => { cancellation?.Cancel(); cancel.Enabled = false; summary.Text = "Annuleren…"; };
            rootBox.TextChanged += (s, e) => InvalidateResults();
            bin.CheckedChanged += (s, e) => InvalidateResults(); 
            obj.CheckedChanged += (s, e) => InvalidateResults();
            nodeModules.CheckedChanged += (s, e) => InvalidateResults();
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            timer.Tick += (s, e) => RefreshProgress();
            FormClosing += (s, e) => { if (busy) { e.Cancel = true; cancellation.Cancel(); summary.Text = "Annuleren… Sluit daarna opnieuw."; } };
            FormClosed += (s, e) => timer.Dispose();
            UpdateButtons();
        }

        private void InvalidateResults()
        {
            searchedRoot = null; rows.Clear(); summary.Text = "Kies Doorzoeken om kandidaten te vinden."; UpdateButtons();
        }

        private void SelectAll(bool value)
        {
            grid.EndEdit(); foreach (var row in rows) row.Selected = value && row.Status != "Verwijderd";
            rows.ResetBindings();
        }

        private void UpdateButtons()
        {
            rootBox.Enabled = browse.Enabled = bin.Enabled = obj.Enabled = scan.Enabled = nodeModules.Enabled = !busy;
            grid.Enabled = all.Enabled = none.Enabled = !busy;
            remove.Enabled = !busy && searchedRoot != null && rows.Any(r => r.Status != "Verwijderd");
            cancel.Enabled = busy;
        }

        private void BeginWork(bool isScan)
        {
            busy = true; scanning = isScan; cancellation = new CancellationTokenSource();
            animation.Visible = true; animation.MarqueeAnimationSpeed = 30;
            UpdateButtons(); timer.Start();
        }

        private void EndWork()
        {
            timer.Stop(); RefreshProgress(); busy = false; scanning = false;
            animation.MarqueeAnimationSpeed = 0; animation.Visible = false;
            current.Text = ""; cancellation.Dispose(); cancellation = null; UpdateButtons();
        }

        private void RefreshProgress()
        {
            string path;
            int batch = 0;
            rows.RaiseListChangedEvents = false;
            while (batch++ < 250 && found.TryDequeue(out path)) rows.Add(new FolderRow { Path = path });
            rows.RaiseListChangedEvents = true;
            if (batch > 1) rows.ResetBindings();
            string message;
            while (errors.TryDequeue(out message))
                if (shownErrors++ < 1000) log.AppendText(message + Environment.NewLine);
            current.Text = Volatile.Read(ref currentPath) ?? "";
            if (scanning && !cancellation.IsCancellationRequested)
                summary.Text = Volatile.Read(ref visitedCount) + " mappen bekeken; " + rows.Count + " kandidaten; " + Volatile.Read(ref errorCount) + " meldingen.";
        }

        private void ReportError(string message) { Interlocked.Increment(ref errorCount); errors.Enqueue(message); }

        private async Task ScanAsync()
        {
            if (!Directory.Exists(rootBox.Text)) { MessageBox.Show(this, "Kies een bestaande hoofdmap."); return; }
            if (!bin.Checked && !obj.Checked && !nodeModules.Checked) { MessageBox.Show(this, "Selecteer bin, obj en/of node_modules."); return; }
            string root;
            try { root = Cleaner.Normalize(rootBox.Text); Cleaner.CheckAncestors(root); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); return; }
            bool includeBin = bin.Checked, includeObj = obj.Checked, includeNodeModules = nodeModules.Checked;
            rows.Clear(); log.Clear(); searchedRoot = null;
            visitedCount = errorCount = shownErrors = 0; currentPath = "";
            BeginWork(true); summary.Text = "Mappen doorzoeken…";
            string outcome;
            try
            {
                await Task.Run(() => Cleaner.Scan(root, includeBin, includeObj, includeNodeModules, found.Enqueue,
                    p => { Interlocked.Increment(ref visitedCount); Volatile.Write(ref currentPath, p); }, ReportError, cancellation.Token));
                searchedRoot = root; outcome = "Zoeken voltooid";
            }
            catch (OperationCanceledException) { outcome = "Zoeken geannuleerd; zoek opnieuw om te verwijderen"; }
            catch (Exception ex) { outcome = "Zoeken mislukt"; ReportError(ex.Message); }
            finally
            {
                // Drain remaining results while preserving the UI animation for large result sets.
                while (!found.IsEmpty) { RefreshProgress(); await Task.Delay(1); }
                EndWork();
            }
            summary.Text = outcome + ": " + rows.Count + " kandidaten, " + errorCount + " meldingen.";
        }

        // Windows shell dialogs run on a dedicated STA thread, keeping the form responsive.
        private static Task RunSta(Action action)
        {
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { action(); completion.SetResult(true); }
                catch (OperationCanceledException) { completion.SetCanceled(); }
                catch (Exception ex) { completion.SetException(ex); }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA); thread.Start(); return completion.Task;
        }

        private async Task RemoveAsync()
        {
            grid.EndEdit();
            var selection = rows.Where(r => r.Selected && r.Status != "Verwijderd").ToArray();
            if (searchedRoot == null || selection.Length == 0) { MessageBox.Show(this, "Vink minimaal één map aan."); return; }
            if (MessageBox.Show(this, selection.Length + " mappen INCLUSIEF ALLE INHOUD naar de Prullenbak verplaatsen?"
                + Environment.NewLine + "Sluit draaiende applicaties en stop builds die deze mappen gebruiken."
                + Environment.NewLine + "Windows kan aanvullende meldingen tonen als de Prullenbak niet beschikbaar is.",
                "Selectie verwijderen", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string root = searchedRoot;
            int removed = 0, failed = 0;
            BeginWork(false); summary.Text = "Geselecteerde mappen verwerken…";
            string outcome = "Voltooid";
            string text = "";
            try
            {
                var summaryUpdate = System.Diagnostics.Stopwatch.StartNew();
                int selectedLength = 0;
                foreach (var row in selection)
                {
                    cancellation.Token.ThrowIfCancellationRequested();
                    current.Text = row.Path; Volatile.Write(ref currentPath, row.Path);
                    try
                    {
                        await RunSta(() => Cleaner.Recycle(root, row.Path, cancellation.Token));
                        row.Status = "Verwijderd"; row.Selected = false; removed++;
                    }
                    catch (OperationCanceledException) { row.Status = "Geannuleerd; controleer de map"; throw; }
                    catch (Exception ex) { row.Status = "Fout: " + ex.Message; failed++; ReportError(row.Path + ": " + ex.Message); }
                    // rows.ResetBindings();
                    int index = rows.IndexOf(row);
                    if (index >= 0)
                        rows.ResetItem(index);
                    selectedLength = selection.Length;
                    // summary.Text = removed + " verwijderd; " + failed + " fouten; " + selection.Length + " geselecteerd.";
                    // summary.Text = $"{selection.Length} geselecteerd; {failed} fouten; Totaal verwijderd: {removed}"; // removed + " verwijderd; " + failed + " fouten; " + selection.Length + " geselecteerd.";
                    if (summaryUpdate.ElapsedMilliseconds >= 200)
                    {
                        text = $"{selectedLength} geselecteerd; {failed} fouten; Totaal verwijderd: {removed}";

                        if (summary.Text != text)
                            summary.Text = text;

                        summaryUpdate.Restart();
                    }
                }
                text = $"{selectedLength} geselecteerd; {failed} fouten; Totaal verwijderd: {removed}";
                if (summary.Text != text)
                    summary.Text = text;
            }

            catch (OperationCanceledException) { outcome = "Geannuleerd; eerdere wijzigingen blijven bewaard"; }
            finally { EndWork(); rows.ResetBindings(); }
            text = $"{outcome}: {failed} fouten; Totaal verwijderd: {removed}";
            if (summary.Text != text)
                summary.Text = text;
        }
    }

    public class BufferedLabel : System.Windows.Forms.Label
    {
        public BufferedLabel()
        {
            SetStyle(
                System.Windows.Forms.ControlStyles.UserPaint |
                System.Windows.Forms.ControlStyles.AllPaintingInWmPaint |
                System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer,
                true);

            AutoSize = false;
        }
    }
}
