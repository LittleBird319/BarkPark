// Bark Park - the window for choosing the keys that work in any program. Each key is made from a list and tick boxes,
// not by pressing it, so a screen reader can't get in the way.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace BarkPark
{
    class HotkeysDialog : Dialog
    {
        readonly Dictionary<string, string> _work = new Dictionary<string, string>();
        readonly ComboBox _action = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ComboBox _key = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox _off, _win, _ctrl, _alt, _shift;
        readonly TextBox _all = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Height = 120 };
        int _at = -1;
        bool _loading;

        /// <summary>What was chosen: the keys that differ from the standard ones, as the settings keep them.</summary>
        public List<HotkeyChoice> Result { get; private set; }

        public HotkeysDialog(Settings s) : base(S.HkTitle, 480, 600)
        {
            foreach (var a in HotkeyText.Actions) _work[a] = HotkeyText.Current(s, a);
            _action.Items.AddRange(HotkeyText.Actions.Select(S.HkName).Cast<object>().ToArray());
            _key.Items.AddRange(HotkeyText.KeyNames.Select(HotkeyText.KeyLabel).Cast<object>().ToArray());
            Add(_action, S.HkAction);
            _off = Add(new CheckBox { Text = S.HkOff, AutoSize = true });
            _win = Add(new CheckBox { Text = S.HkWin, AutoSize = true });
            _ctrl = Add(new CheckBox { Text = S.HkCtrl, AutoSize = true });
            _alt = Add(new CheckBox { Text = S.HkAlt, AutoSize = true });
            _shift = Add(new CheckBox { Text = S.HkShift, AutoSize = true });
            Add(_key, S.HkKey);
            Add(_all, S.HkAll);
            _action.SelectedIndexChanged += (o, e) => { Store(); _at = _action.SelectedIndex; LoadAction(); };
            foreach (var c in new[] { _off, _win, _ctrl, _alt, _shift }) c.CheckedChanged += (o, e) => { if (!_loading) { Store(); Summary(); } };
            _key.SelectedIndexChanged += (o, e) => { if (!_loading) { Store(); Summary(); } };
            var reset = Button(S.HkReset, (o, e) => { foreach (var a in HotkeyText.Actions) _work[a] = HotkeyText.Default(a); LoadAction(); Summary(); });
            var ok = Button("OK", (o, e) => { if (Check()) DialogResult = DialogResult.OK; });
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(reset, ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
            _action.SelectedIndex = 0;
            Summary();
        }

        string Action { get { return _at < 0 ? null : HotkeyText.Actions[_at]; } }

        void LoadAction()
        {
            if (Action == null) return;
            _loading = true;
            int mods, vk;
            var text = _work[Action];
            bool on = HotkeyText.TryParse(text, out mods, out vk);
            _off.Checked = !on;
            _win.Checked = on && (mods & HotkeyText.Win) != 0;
            _ctrl.Checked = on && (mods & HotkeyText.Control) != 0;
            _alt.Checked = on && (mods & HotkeyText.Alt) != 0;
            _shift.Checked = on && (mods & HotkeyText.Shift) != 0;
            var name = on ? text.Split('+').Last().Trim() : "";
            int k = Array.FindIndex(HotkeyText.KeyNames, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
            _key.SelectedIndex = k < 0 ? 0 : k;
            _loading = false;
        }

        void Store()
        {
            if (Action == null || _loading) return;
            int mods = (_win.Checked ? HotkeyText.Win : 0) | (_ctrl.Checked ? HotkeyText.Control : 0)
                     | (_alt.Checked ? HotkeyText.Alt : 0) | (_shift.Checked ? HotkeyText.Shift : 0);
            _work[Action] = _off.Checked ? "" : HotkeyText.Make(mods, HotkeyText.KeyNames[Math.Max(0, _key.SelectedIndex)]);
        }

        void Summary()
        {
            _all.Text = string.Join("\r\n", HotkeyText.Actions.Select(a =>
            {
                var spoken = HotkeyText.Spoken(_work[a]);
                return S.HkName(a) + ": " + (spoken == "" ? S.HkOffWord : spoken);
            }));
        }

        bool Check()
        {
            Store();
            var seen = new Dictionary<string, string>();
            foreach (var a in HotkeyText.Actions)
            {
                var text = _work[a];
                if (text == "") continue;
                int mods, vk;
                if (!HotkeyText.TryParse(text, out mods, out vk)) { Say(S.HkNeedModifier(a)); return false; }
                var key = mods + "/" + vk;
                string other;
                if (seen.TryGetValue(key, out other)) { Say(S.HkSame(other, a)); return false; }
                seen[key] = a;
            }
            Result = HotkeyText.Actions.Where(a => _work[a] != HotkeyText.Default(a))
                .Select(a => new HotkeyChoice { Action = a, Keys = _work[a] }).ToList();
            return true;
        }

        void Say(string words) { MessageBox.Show(this, words, S.AppName); }
    }
}
