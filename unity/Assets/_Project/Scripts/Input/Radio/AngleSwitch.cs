using System;

namespace Fpv450.Input.Radio
{
    /// <summary>
    /// The ANGLE switch's choice in Calibrate (D-196, angle-mode design 8), engine-free and on the radio alone, as the
    /// restart switch's (SwitchChoice). The pilot flips the switch and the app finds it: the axis or button that settles
    /// (within 2 % of its range for SettleUs) a quarter of its range or more from where it last settled, so nothing in
    /// motion is taken. Where it settled is on, where it was is off, and on is a window about the first (Window), so a
    /// three-position switch's middle or end binds as well as a two-position switch. A flip on looks the same as the flip
    /// off of a switch that was already on, so the page then stays (Prompt): it shows the state as the switch is flipped,
    /// and Reverse swaps it. The choice changes nothing itself; the screen keeps Result on the pilot's OK. The profile's
    /// sticks are never offered; its arm and restart switches, and any channel that moves with one, are refused by name.
    /// </summary>
    public sealed class AngleChoice
    {
        /// <summary>Within 2 % of its range (CalibrationWizard.StillBand) this long: settled. Assumed: over a switch's
        /// bounce, two radio updates at 50 Hz and a pass through a three-position switch's middle; under a tap.</summary>
        public const long SettleUs = 100000;

        const int Buttons = 64;

        // One axis's or button's stillness: its values since Since stay from Lo to Hi; At is where it last settled.
        sealed class Track
        {
            public int Lo, Hi, At;
            public long Since;
        }

        readonly CalibrationProfile _profile;
        readonly RadioAxis[] _axes;
        Track[] _tracks; // the axes, then the buttons (0 released, 1 pressed)
        ArmCalibration _refused; // the arm or the restart switch, moved last
        long _refusedAt, _moved, _last;
        int _found, _on, _off, _now; // the switch found, its two places and its value in the last report
        bool _isOn;

        /// <param name="profile">The profile the switch is chosen for: its sticks, arm and restart switches are not taken.</param>
        public AngleChoice(CalibrationProfile profile, RadioAxis[] axes)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _axes = axes ?? throw new ArgumentNullException(nameof(axes));
        }

        /// <summary>The switch found, the way round it is now; null until then.</summary>
        public SwitchWindow Result { get; private set; }

        /// <summary>What the pilot does now, in plain words; once the switch is found, its state in the last report.</summary>
        public string Prompt =>
            Result != null ? char.ToUpperInvariant(Result.Where[0]) + Result.Where.Substring(1) + ". ANGLE is " + (_isOn ? "ON" : "OFF") + " now."
            : _refused != null ? "That is the " + (_refused == _profile.Arm ? "arm" : "restart") + " switch (" + _refused.Where
                + "). Flip it back, and use a switch on another channel for ANGLE."
            : "Flip the ANGLE switch on, or press its button.";

        /// <summary>What to check when no switch has moved for SwitchChoice.NoSwitchUs, likeliest first; else null.</summary>
        public string Help => Result == null && _last - _moved >= SwitchChoice.NoSwitchUs
            ? "If the switch is already on, flip it off and back on.\n" +
              "If it still does nothing, the radio sends it on no channel. On the TX12: MDL → MIXES, pick an empty channel from CH5 " +
              "to CH8, set its Source to the switch, then press Bind again. " + MiddleLimit
            : null;

        const string MiddleLimit = "A switch's middle position needs one of channels 5 to 8.";

        /// <summary>Takes one report, in arrival order: the first is where everything rests.</summary>
        public void Feed(RadioReport r)
        {
            _last = r.HostUs;
            if (Result != null)
            {
                _now = Value(r, _found);
                _isOn = Result.On(r);
                return;
            }
            if (_tracks == null)
            {
                _tracks = new Track[_axes.Length + Buttons];
                for (int i = 0; i < _tracks.Length; i++)
                {
                    int v = Value(r, i);
                    _tracks[i] = new Track { Lo = v, Hi = v, At = v, Since = r.HostUs };
                }
                _moved = r.HostUs;
                return;
            }

            int found = -1, most = 0;
            for (int i = 0; i < _tracks.Length; i++)
            {
                Track t = _tracks[i];
                int v = Value(r, i);
                bool axis = i < _axes.Length;
                double range = axis ? _axes[i].Max - _axes[i].Min : 1, quarter = CalibrationWizard.ArmChange * range;
                t.Lo = Math.Min(t.Lo, v);
                t.Hi = Math.Max(t.Hi, v);
                if (t.Hi - t.Lo > CalibrationWizard.StillBand * range)
                {
                    t.Lo = t.Hi = v;
                    t.Since = r.HostUs;
                }

                ArmControl control = axis ? ArmControl.Axis : ArmControl.Button;
                int index = axis ? i : i - _axes.Length;
                bool free = Free(_profile, control, index);
                ArmCalibration taken = Is(_profile.Arm, control, index) ? _profile.Arm : Is(_profile.Restart, control, index) ? _profile.Restart : null;
                if ((free || taken != null) && Math.Abs(v - t.At) >= quarter) _moved = r.HostUs;
                if (taken != null && Math.Abs(v - t.At) >= quarter)
                {
                    _refused = taken;
                    _refusedAt = r.HostUs;
                }

                if (r.HostUs - t.Since < SettleUs) continue;
                int place = (t.Lo + t.Hi) / 2, was = t.At, move = Math.Abs(place - was);
                t.At = place;
                if (!free || move < quarter) continue;
                // It moved within SettleUs of the arm or the restart switch: that switch drives it too.
                if (_refused != null && r.HostUs - _refusedAt <= SettleUs) continue;
                // A switch on several channels at once: the axis that moved most, and an axis before a button.
                if (axis ? move <= most : found >= 0) continue;
                most = move;
                found = i;
                _on = place;
                _off = was;
            }
            if (found < 0) return;
            _found = found;
            _now = Value(r, found);
            Set();
        }

        /// <summary>The other way round: where the switch is now on, its place becomes off and the other on; where it is
        /// off, its place becomes on, a three-position switch's third place too.</summary>
        public void Reverse()
        {
            int on = _on;
            _on = _isOn ? _off : _now;
            _off = on;
            Set();
        }

        // On within a quarter of the distance from on to off about on, and on to the axis's end when on lies in the outer
        // quarter of its range; a button on as it is at on.
        void Set()
        {
            if (_found >= _axes.Length)
                Result = new SwitchWindow { Control = ArmControl.Button, Index = _found - _axes.Length, Low = _on, High = _on };
            else
            {
                RadioAxis axis = _axes[_found];
                int reach = (Math.Abs(_on - _off) + 3) / 4;
                double outer = CalibrationWizard.ArmChange * (axis.Max - axis.Min);
                Result = new SwitchWindow
                {
                    Control = ArmControl.Axis,
                    Index = _found,
                    Low = _on - axis.Min <= outer ? axis.Min : _on - reach,
                    High = axis.Max - _on <= outer ? axis.Max : _on + reach,
                };
            }
            _isOn = _now >= Result.Low && _now <= Result.High;
        }

        int Value(RadioReport r, int i) => i < _axes.Length ? r.Axes[i] : (int)((r.Buttons >> (i - _axes.Length)) & 1);

        /// <summary>The switch is one, and none of the profile's sticks, its arm or its restart switch.</summary>
        public static bool Free(CalibrationProfile p, SwitchWindow sw) => sw.Control != ArmControl.None && Free(p, sw.Control, sw.Index);

        static bool Free(CalibrationProfile p, ArmControl control, int index) =>
            SwitchChoice.Free(p, control, index) && !Is(p.Restart, control, index);

        static bool Is(ArmCalibration sw, ArmControl control, int index) => sw.Control == control && sw.Index == index;

        /// <summary>A new calibration of the last profile's radio keeps its ANGLE switch, when it left it free.</summary>
        public static void Keep(CalibrationProfile last, CalibrationProfile next)
        {
            if (last != null && last.Device == next.Device && Free(next, last.Angle)) next.Angle = last.Angle.Clone();
        }

        /// <summary>After the restart switch is bound: ANGLE is unbound if that took its channel, so one flip never does both.</summary>
        public static void Release(CalibrationProfile p)
        {
            if (!Free(p, p.Angle)) p.Angle = new SwitchWindow();
        }

        /// <summary>What must come before Bind, for the row; null when it can be pressed.</summary>
        public static string Blocked(bool connected, CalibrationProfile profile) =>
            !connected ? "connect the radio" : profile == null ? "calibrate the radio first" : null;

        /// <summary>The line under the row, or null: a button that is on while released may be the middle of a three-position
        /// switch on a channel the radio sends as a button, where its low end reads the same.</summary>
        public static string Warning(SwitchWindow sw) => sw.Control == ArmControl.Button && sw.High == 0 ? MiddleLimit : null;
    }
}
