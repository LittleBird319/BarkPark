// Bark Park - the settings window (Control+Shift+S). Changes take effect when you choose OK.

using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace BarkPark
{
    class SettingsDialog : Dialog
    {
        readonly List<Action> _save = new List<Action>();

        public SettingsDialog(Settings s) : base(S.SettingsTitle, 480, 680)
        {
            Check(S.SetResume, s.Resume, v => s.Resume = v);
            Check(S.SetHideBoosts, s.HideBoosts, v => s.HideBoosts = v);
            Check(S.SetNoEmojis, s.NoEmojis, v => s.NoEmojis = v);
            Combo(S.SetOrderLabel, S.SetOrders, s.NewestAtBottom ? 1 : 0, v => s.NewestAtBottom = v == 1);
            Combo(S.SetTimesLabel, S.SetTimeStyles, s.Times, v => s.Times = v);
            Check(S.SetShowApp, !s.NoApp, v => s.NoApp = !v);
            Check(S.SetAutoFetch, !s.NoAutoFetch, v => s.NoAutoFetch = !v);
            Check(S.SetSounds, !s.NoSounds, v => s.NoSounds = !v);
            Check(S.SetPictures, !s.NoPictures, v => s.NoPictures = !v);
            Check(S.SetInline, !s.NoInlinePictures, v => s.NoInlinePictures = !v);
            Combo(S.SetTextLabel, S.SetTextSizes, s.TextSize, v => s.TextSize = v);
            Check(S.SetContrast, s.HighContrast, v => s.HighContrast = v);
            Check(S.SetFun, s.Fun, v => s.Fun = v);
            Check(S.SetUpdates, !s.NoUpdateCheck, v => s.NoUpdateCheck = !v);
            // Kept by Windows, not in the settings file: only changed if you changed it here.
            var starts = StartWithWindows.On;
            Check(S.SetStartWithWindows, starts, v => { if (v != starts) StartWithWindows.Set(v); });
            Check(S.SetKeepOpen, s.KeepWindowOpen, v => s.KeepWindowOpen = v);
            Check(S.SetGlobalKeys, !s.NoGlobalKeys, v => s.NoGlobalKeys = !v);
            // These are windows of their own, and keep their changes even if you cancel here.
            Buttons(Button(S.SetFilters, (o, e) => { using (var d = new FiltersDialog(s)) d.ShowDialog(this); Refresh_(s); }),
                    Button(S.SetChooseSounds, (o, e) => { using (var d = new SoundsDialog(s)) d.ShowDialog(this); }),
                    Button(S.SetChooseKeys, (o, e) => { using (var d = new HotkeysDialog(s)) if (d.ShowDialog(this) == DialogResult.OK) s.Hotkeys = d.Result; }));
            var ok = Button("OK", (o, e) => { foreach (var save in _save) save(); }, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
        }

        CheckBox _boosts;

        // "Hide boosts" is in the filters window too: show what was chosen there.
        void Refresh_(Settings s) { _boosts.Checked = s.HideBoosts; }

        void Check(string text, bool on, Action<bool> set)
        {
            var box = Add(new CheckBox { Text = text, Checked = on, AutoSize = true });
            if (text == S.SetHideBoosts) _boosts = box;
            _save.Add(() => set(box.Checked));
        }

        void Combo(string label, string[] choices, int chosen, Action<int> set)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(choices);
            box.SelectedIndex = Math.Max(0, Math.Min(chosen, choices.Length - 1));
            Add(box, label);
            _save.Add(() => set(box.SelectedIndex));
        }
    }
}
