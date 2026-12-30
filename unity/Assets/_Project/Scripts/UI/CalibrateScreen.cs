using System;
using System.Collections.Generic;
using Fpv450.Input.Radio;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using UnityEngine;

namespace Fpv450.UI
{
    /// <summary>
    /// The Calibrate screen's wizard (p6-input-app 1.2, INP-02), plain IMGUI until the pilot judges the look at G7.
    /// The menu (1.4) opens it with the app's RadioReader in Reader; without one it opens its own on the first radio.
    /// After Start, the radio alone drives it: every report reaches the wizard through the reader's tap with its
    /// arrival stamp, so nothing depends on the frame rate. The live bars show each raw axis and the sticks as the
    /// flight will get them (the reader's map). A clean calibration is saved under the radio's name, made the active
    /// profile and put into the reader's map at once; one with an axis too narrow is not saved. Profiles are listed to
    /// pick the active one, and renamed with the keyboard if the pilot wants to, after the calibration. The Rates tab
    /// (1.3) edits the rates and the throttle curve, and the Tuning tab (D-173) the PIDs, feedforward, the motor idle and
    /// TPA, the deadbands and RC smoothing (RatesPanel's two pages); both are offered whenever the wizard is not running.
    /// The restart switch (the pilot, 2026-11-25) is chosen on the radio for the active profile (SwitchChoice: a tap, or
    /// flip it on, then off), and kept by a new calibration of the same radio when it is still free. Its row (w24-flight-fixes
    /// 1.7), under the arm switch's: where it is, its live raw value, ON or off, and the presses the reader has counted
    /// since it was set here (RadioReader.RestartFlips, as in flight), with Bind; after 5 s with nothing free moving, the
    /// choice says how to give the switch a channel on the TX12.
    /// The ANGLE switch (D-196) has its row under the restart's, with Bind and Unbind: the pilot flips it, the app finds its
    /// channel and shows its state as it is flipped, with OK, Reverse and Cancel, and only OK saves it (AngleChoice). It is
    /// kept as the restart switch is; the flight does not read it yet (angle-mode 2.2).
    /// </summary>
    public sealed class CalibrateScreen : MonoBehaviour
    {
        /// <summary>The app's reader; null opens one here for as long as the screen is enabled.</summary>
        public RadioReader Reader;

        /// <summary>The Back button: the menu closes the screen.</summary>
        public event Action Closed;

        /// <summary>The tab shown when the wizard is not running: 0 the radio, 1 the rates, 2 the tuning (the smoke test's shots).</summary>
        public int Tab { get => _tab; set => _tab = value; }

        RadioReader _own;
        CalibrationStore _store;
        string _storeError;
        CalibrationWizard _wizard;
        SwitchChoice _switch;
        AngleChoice _angle;
        ReportTap _tap;
        RadioReport _report, _latest = new RadioReport(0);
        long _flipsFrom; // the reader's restart count when the active profile's switch was set on it
        bool _saved;
        string _rename = "";
        GUIStyle _title, _text, _small;
        Texture2D _white;
        RatesPanel _rates;
        int _tab;
        static readonly string[] Tabs = { "Radio", "Rates", "Tuning" };

        /// <summary>
        /// QA's finding 13: a radio that updates more slowly than this has a healthy step of EdgeTX's floor gain (1024 / 100
        /// counts) on the jump rule's fastest accepted sweep (its 10–90 % band in MinTransitUs), about 4.4 ms. That is an
        /// RF module setting the mixer's period, so the Done screen says so, for a refusal and a saved profile alike.
        /// </summary>
        public static readonly long SlowRadioUs = (long)Math.Round(2 * CalibrationWizard.PitfallStep * CalibrationWizard.MinTransitUs / (1 - 2 * CalibrationWizard.EndBand));

        /// <summary>The note for a radio that updates every updateUs, or null when it is quick enough.</summary>
        public static string SlowRadioNote(long updateUs) => updateUs > SlowRadioUs
            ? "The radio updates its USB output only every " + (updateUs / 1000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
              + " ms (an RF module is on): switch it off for the sim."
            : null;

        // The app's reader, or one opened here on first use, so the menu can set Reader just after enabling the screen.
        RadioReader Radio
        {
            get
            {
                if (Reader != null) return Reader;
                if (_own == null)
                {
                    _own = new RadioReader(() => WinHid.OpenFirst(HostClock.Instance));
                    _own.Start();
                }
                return _own;
            }
        }

        void OnEnable()
        {
            try
            {
                _store = CalibrationStore.Load(Application.persistentDataPath);
            }
            catch (Exception e)
            {
                _store = new CalibrationStore(Application.persistentDataPath);
                _storeError = CalibrationStore.FileName + " could not be read (" + e.Message + "); a new calibration replaces it.";
            }
            _rates = new RatesPanel(Application.persistentDataPath);
        }

        void Start()
        {
            CalibrationProfile active = _store.ActiveProfile;
            if (active != null) Radio.Map = new CalibratedStickMap(active);
            WatchRestart();
        }

        // The active profile's restart switch on the reader, counted on its input thread as in flight; the row's count from now.
        void WatchRestart()
        {
            RadioReader r = Radio;
            r.RestartSwitch = _store.ActiveProfile?.Restart;
            _flipsFrom = r.RestartFlips;
        }

        void OnDisable()
        {
            _rates?.Save();
            Stop();
            _own?.Stop();
            _own = null;
        }

        void Begin()
        {
            RadioReader r = Radio;
            _wizard = new CalibrationWizard(r.DeviceName, r.Source, r.Axes);
            _saved = false;
            Listen(r);
        }

        // The restart switch's choice, for the active profile.
        void ChooseSwitch()
        {
            RadioReader r = Radio;
            _switch = new SwitchChoice(_store.ActiveProfile, r.Axes);
            Listen(r);
        }

        // The ANGLE switch's choice, for the active profile.
        void ChooseAngle()
        {
            RadioReader r = Radio;
            _angle = new AngleChoice(_store.ActiveProfile, r.Axes);
            Listen(r);
        }

        void Listen(RadioReader r)
        {
            _tap = new ReportTap(r.Axes.Length);
            _report = new RadioReport(r.Axes.Length);
            r.Tap = _tap;
        }

        void Stop()
        {
            RadioReader r = Reader ?? _own;
            if (r != null && r.Tap == _tap) r.Tap = null;
            _tap = null;
        }

        void Update()
        {
            if ((_wizard == null && _switch == null && _angle == null) || _tap == null) return;
            if (!Radio.Connected)
            {
                Stop();
                _wizard = null;
                _switch = null;
                _angle = null;
                return;
            }
            if (_switch != null)
            {
                while (_tap.TryRead(_report)) _switch.Feed(_report);
                if (_switch.Step == SwitchStep.Done) SwitchChosen();
                return;
            }
            if (_angle != null)
            {
                while (_tap.TryRead(_report)) _angle.Feed(_report);
                return;
            }
            while (_tap.TryRead(_report)) _wizard.Feed(_report);
            if (_wizard.Step != CalibrationStep.Done) return;
            Stop();
            if (_wizard.Failed) return;
            // The same radio's restart switch carries over, if the new calibration left it free.
            CalibrationProfile last = _store.ActiveProfile;
            if (last != null && last.Device == _wizard.Profile.Device && SwitchChoice.Free(_wizard.Profile, last.Restart))
                _wizard.Profile.Restart = last.Restart.Clone();
            AngleChoice.Keep(last, _wizard.Profile);
            _store.Put(_wizard.Profile);
            try
            {
                _store.Save();
                _storeError = null;
            }
            catch (Exception e)
            {
                _storeError = "The profile could not be saved: " + e.Message;
            }
            Radio.Map = new CalibratedStickMap(_wizard.Profile);
            WatchRestart();
            _rename = _wizard.Profile.Name;
            _saved = true;
        }

        // The chosen switch into the active profile (and the finished wizard's copy of it, which a rename puts back), saved.
        void SwitchChosen()
        {
            Stop();
            CalibrationProfile p = _store.ActiveProfile;
            p.Restart = _switch.Result.Clone();
            if (_wizard != null && _wizard.Profile.Name == p.Name) _wizard.Profile.Restart = _switch.Result.Clone();
            _switch = null;
            AngleChoice.Release(p);
            SetAngle(p.Angle);
            WatchRestart();
        }

        // The ANGLE switch into the active profile (and the finished wizard's copy of it, which a rename puts back), saved, and
        // on the reader: its map keeps a copy of the profile.
        void SetAngle(SwitchWindow angle)
        {
            CalibrationProfile p = _store.ActiveProfile;
            p.Angle = angle;
            if (_wizard != null && _wizard.Profile.Name == p.Name) _wizard.Profile.Angle = angle.Clone();
            Radio.Map = new CalibratedStickMap(p);
            Save();
        }

        // ---- Drawing ----

        void Styles()
        {
            if (_white != null) return;
            _white = Texture2D.whiteTexture;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, wordWrap = true };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            _title.normal.textColor = _text.normal.textColor = Color.white;
            _small.normal.textColor = AppStyle.Ink(new Color(0.75f, 0.75f, 0.75f));
        }

        void OnGUI()
        {
            AppStyle.Begin();
            Styles();
            AppStyle.DrawGround();
            float w = Mathf.Min(900, Screen.width - 32);
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2, 24, w, Screen.height - 48));
            GUILayout.Label("Calibrate", _title);
            if ((_wizard != null && _wizard.Step != CalibrationStep.Done) || _switch != null || _angle != null) _tab = 0;
            else
            {
                GUILayout.BeginHorizontal(GUILayout.Width(480));
                _tab = AppStyle.Segments(_tab, Tabs, 36);
                GUILayout.EndHorizontal();
                GUILayout.Space(12);
            }
            if (_tab > 0) _rates.Draw(w, _tab - 1);
            else
            {
                RadioReader r = Radio;
                if (!r.Connected)
                {
                    GUILayout.Label("Connect the radio by USB in joystick mode.", _text);
                    AngleRow(false, false);
                }
                else
                {
                    GUILayout.Label(r.DeviceName, _small);
                    GUILayout.Space(12);
                    if (_switch != null) Choosing();
                    else if (_angle != null) ChoosingAngle();
                    else if (_wizard == null) Idle();
                    else if (_wizard.Step != CalibrationStep.Done) Running();
                    else Finished();
                    GUILayout.Space(16);
                    Bars(r);
                }
                if (_storeError != null) GUILayout.Label(_storeError, _small);
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Back", GUILayout.Width(160), GUILayout.Height(36))) Back();
            GUILayout.EndArea();
        }

        /// <summary>The Back button's: the wizard dropped, the rates saved, and the menu told.</summary>
        public void Back()
        {
            _wizard = null;
            _switch = null;
            _angle = null;
            Stop();
            _rates.Save();
            Closed?.Invoke();
        }

        void Idle()
        {
            if (GUILayout.Button("Start", GUILayout.Width(160), GUILayout.Height(40))) Begin();
            SwitchRows(Radio);
            Profiles();
        }

        // The arm switch's row, read-only, and the restart switch's with Bind, for the active profile (none before the
        // first calibration): where each is, its raw value now and ON or off; the restart's presses counted since it was set.
        // Then the ANGLE switch's.
        void SwitchRows(RadioReader r)
        {
            CalibrationProfile p = _store.ActiveProfile;
            if (p == null)
            {
                GUILayout.Space(12);
                AngleRow(true, false);
                return;
            }
            if (_latest.Axes.Length != r.Axes.Length) _latest = new RadioReport(r.Axes.Length);
            bool live = r.ReadLatest(_latest);
            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Arm", _text, GUILayout.Width(110));
            GUILayout.Label(SwitchNow(p.Arm, _latest, live), _text);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Restart", _text, GUILayout.Width(110));
            string now = SwitchNow(p.Restart, _latest, live);
            if (p.Restart.Control != ArmControl.None) now += "  ·  restarts seen: " + (r.RestartFlips - _flipsFrom);
            GUILayout.Label(now, _text);
            if (GUILayout.Button("Bind", GUILayout.Width(120), GUILayout.Height(32))) ChooseSwitch();
            GUILayout.EndHorizontal();
            AngleRow(true, live);
        }

        // The ANGLE switch's row: where it is, its raw value now and ON or off (_latest), Unbind once bound, and Bind; what
        // must come first instead, and no Bind, without a radio or a calibration.
        void AngleRow(bool connected, bool live)
        {
            CalibrationProfile p = _store.ActiveProfile;
            string blocked = AngleChoice.Blocked(connected, p);
            GUILayout.BeginHorizontal();
            GUILayout.Label("ANGLE", _text, GUILayout.Width(110));
            GUILayout.Label(blocked ?? SwitchNow(p.Angle.Control, p.Angle.Index, p.Angle.Where, p.Angle.On(_latest), _latest, live), _text);
            if (blocked == null && p.Angle.Control != ArmControl.None && GUILayout.Button("Unbind", GUILayout.Width(120), GUILayout.Height(32)))
                SetAngle(new SwitchWindow());
            GUI.enabled = blocked == null;
            if (GUILayout.Button("Bind", GUILayout.Width(120), GUILayout.Height(32))) ChooseAngle();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            string warning = blocked == null ? AngleChoice.Warning(p.Angle) : null;
            if (warning != null) GUILayout.Label(warning, _small);
        }

        static string SwitchNow(ArmCalibration sw, RadioReport latest, bool live) =>
            SwitchNow(sw.Control, sw.Index, sw.Where, CalibratedStickMap.Armed(latest, sw), latest, live);

        // A switch's row: "channel 6  ·  now 2047  ON", or "not set"; where it is alone before the radio's first report.
        static string SwitchNow(ArmControl control, int index, string where, bool on, RadioReport latest, bool live)
        {
            if (control == ArmControl.None) return "not set";
            if (!live) return where;
            string raw = control == ArmControl.Axis
                ? (index < latest.Axes.Length ? latest.Axes[index].ToString() : "none")
                : ((latest.Buttons >> index) & 1) != 0 ? "pressed" : "released";
            return where + "  ·  now " + raw + "  " + (on ? "ON" : "off");
        }

        void Choosing()
        {
            GUILayout.Label("Restart switch", _small);
            GUILayout.Label(_switch.Prompt, _title);
            if (_switch.NoSwitch) GUILayout.Label(SwitchChoice.NoSwitchHelp, _text);
            else GUILayout.Label("Only a switch the radio sends on a channel shows here: if yours does nothing, give it a channel in the radio's mixer.", _small);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cancel", GUILayout.Width(160), GUILayout.Height(36)))
            {
                Stop();
                _switch = null;
            }
            if (_switch != null && _switch.NoSwitch && GUILayout.Button("Bind again", GUILayout.Width(160), GUILayout.Height(36))) ChooseSwitch();
            GUILayout.EndHorizontal();
        }

        // The ANGLE switch asked for; once found, its live state until OK saves it or Cancel keeps the old binding.
        void ChoosingAngle()
        {
            AngleChoice angle = _angle;
            GUILayout.Label(angle.Prompt, _title);
            string help = angle.Help;
            if (help != null) GUILayout.Label(help, _text);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            if (angle.Result != null)
            {
                if (GUILayout.Button("OK", GUILayout.Width(160), GUILayout.Height(36)))
                {
                    Stop();
                    SetAngle(angle.Result);
                    _angle = null;
                }
                if (GUILayout.Button("Reverse", GUILayout.Width(160), GUILayout.Height(36))) angle.Reverse();
            }
            if (GUILayout.Button("Cancel", GUILayout.Width(160), GUILayout.Height(36)))
            {
                Stop();
                _angle = null;
            }
            if (help != null && GUILayout.Button("Bind again", GUILayout.Width(160), GUILayout.Height(36))) ChooseAngle();
            GUILayout.EndHorizontal();
        }

        void Running()
        {
            int step = (int)_wizard.Step + 1, steps = (int)CalibrationStep.Done;
            GUILayout.Label("Step " + step + " of " + steps, _small);
            GUILayout.Label(_wizard.Prompt, _title);
        }

        void Finished()
        {
            GUILayout.Label(_wizard.Prompt, _title);
            CalibrationProfile p = _wizard.Profile;
            GUILayout.Label("Channels " + p.Order + ", arm on " + p.Arm.Where + ", " + RestartOn(p) + ".", _text);
            foreach (CalibrationFinding f in _wizard.Findings) GUILayout.Label("• " + f.Message, _text);
            string slow = SlowRadioNote(_wizard.UpdateUs);
            if (slow != null) GUILayout.Label("• " + slow, _text);
            if (_saved)
            {
                GUILayout.Label("Saved as the active profile.", _small);
                GUILayout.BeginHorizontal();
                _rename = GUILayout.TextField(_rename, GUILayout.Width(320), GUILayout.Height(30));
                if (GUILayout.Button("Rename", GUILayout.Width(120), GUILayout.Height(30)) && _rename.Trim().Length > 0 && _rename != p.Name)
                {
                    _store.Profiles.RemoveAll(x => x.Name == p.Name);
                    p.Name = _rename.Trim();
                    _store.Put(p);
                    Save();
                }
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Calibrate again", GUILayout.Width(200), GUILayout.Height(36))) Begin();
            if (_saved) SwitchRows(Radio);
        }

        static string RestartOn(CalibrationProfile p) => p.Restart.Control == ArmControl.None ? "no restart switch" : "restart on " + p.Restart.Where;

        void Profiles()
        {
            if (_store.Profiles.Count == 0) return;
            GUILayout.Space(12);
            GUILayout.Label("Profiles", _small);
            foreach (CalibrationProfile p in _store.Profiles)
            {
                bool active = p.Name == _store.Active;
                if (GUILayout.Toggle(active, " " + p.Name + "  (" + p.Order + ", arm on " + p.Arm.Where + ", " + RestartOn(p) + ")", GUILayout.Height(26)) && !active)
                {
                    _store.Active = p.Name;
                    Radio.Map = new CalibratedStickMap(p);
                    Save();
                    WatchRestart();
                }
            }
        }

        void Save()
        {
            try
            {
                _store.Save();
            }
            catch (Exception e)
            {
                _storeError = "The profiles could not be saved: " + e.Message;
            }
        }

        // The live bars: every raw axis over its logical range, then the sticks as the flight gets them.
        void Bars(RadioReader r)
        {
            RadioAxis[] axes = r.Axes;
            if (_latest.Axes.Length != axes.Length) _latest = new RadioReport(axes.Length);
            if (!r.ReadLatest(_latest)) return;
            GUILayout.Label("Raw", _small);
            for (int i = 0; i < axes.Length; i++)
            {
                float v = axes[i].Max > axes[i].Min ? (_latest.Axes[i] - axes[i].Min) / (float)(axes[i].Max - axes[i].Min) : 0;
                Bar("ch" + (i + 1), v, false, _latest.Axes[i].ToString());
            }
            var on = new List<string>();
            for (int b = 0; b < 64; b++)
                if (((_latest.Buttons >> b) & 1) != 0) on.Add((b + 1).ToString());
            GUILayout.Label("Buttons on: " + (on.Count == 0 ? "none" : string.Join(", ", on)), _small);

            r.Map.Map(_latest, axes, out StickSample s);
            GUILayout.Space(8);
            GUILayout.Label("Calibrated", _small);
            Bar("Roll", (float)s.Roll, true, s.Roll.ToString("+0.00;-0.00"));
            Bar("Pitch", (float)s.Pitch, true, s.Pitch.ToString("+0.00;-0.00"));
            Bar("Yaw", (float)s.Yaw, true, s.Yaw.ToString("+0.00;-0.00"));
            Bar("Throttle", (float)s.Throttle, false, s.Throttle.ToString("0.00"));
            GUILayout.Label(s.Arm ? "ARMED" : "disarmed", _text);
        }

        // centred: −1 to +1 from the middle; otherwise 0 to 1 from the left.
        void Bar(string label, float v, bool centred, string value)
        {
            Rect row = GUILayoutUtility.GetRect(10, 22, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(row.x, row.y, 90, row.height), label, _small);
            var track = new Rect(row.x + 96, row.y + 5, row.width - 96 - 80, row.height - 10);
            GUI.color = new Color(0.22f, 0.22f, 0.24f);
            GUI.DrawTexture(track, _white);
            GUI.color = new Color(0.85f, 0.85f, 0.85f);
            v = Mathf.Clamp(v, centred ? -1 : 0, 1);
            float mid = track.x + track.width / 2;
            Rect fill = centred
                ? new Rect(Mathf.Min(mid, mid + v * track.width / 2), track.y, Mathf.Abs(v) * track.width / 2, track.height)
                : new Rect(track.x, track.y, v * track.width, track.height);
            GUI.DrawTexture(fill, _white);
            GUI.color = Color.white;
            GUI.Label(new Rect(track.xMax + 8, row.y, 72, row.height), value, _small);
        }
    }
}
