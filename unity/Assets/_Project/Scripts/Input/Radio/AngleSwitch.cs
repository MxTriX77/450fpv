using System;
using System.Collections.Generic;

namespace Fpv450.Input.Radio
{
    /// <summary>
    /// The ANGLE switch's choice in Calibrate (D-196, angle-mode design 8), engine-free and on the radio alone, as the
    /// restart switch's (SwitchChoice): the pilot flips the switch on and leaves it, and the app finds its channel or
    /// button. A place counts once the value has stayed within 2 % of its range for SettleUs, so nothing in motion is
    /// taken; the switch is the one that then rests for RestUs a quarter of its range or more from another place it settled
    /// at since Bind. Where it rests is on, the last such other place is off, and on is a window about the first
    /// (Window), so a three-position switch's middle or end binds as well as a two-position switch, and one already on
    /// binds once flipped off and back on. The profile's sticks are never offered; its arm and restart switches are
    /// refused by name.
    /// </summary>
    public sealed class AngleChoice
    {
        /// <summary>Within 2 % of its range (CalibrationWizard.StillBand) this long: settled. The wizard's arm hold.</summary>
        public const long SettleUs = CalibrationWizard.ArmHoldUs;

        /// <summary>At rest this long: the on position. Assumed, over a pause in a three-position switch's middle.</summary>
        public const long RestUs = 1000000;

        const int Buttons = 64;

        // One axis's or button's stillness: the values since Since stay from Lo to Hi; Places is where it settled, At the
        // last of them (its first value until then).
        sealed class Track
        {
            public int Lo, Hi, At;
            public long Since;
            public bool Settled;
            public readonly List<int> Places = new List<int>();
        }

        readonly CalibrationProfile _profile;
        readonly RadioAxis[] _axes;
        Track[] _tracks; // the axes, then the buttons (0 released, 1 pressed)
        ArmCalibration _refused; // the arm or the restart switch, moved last
        long _moved, _last;

        /// <param name="profile">The profile the switch is chosen for: its sticks, arm and restart switches are not taken.</param>
        public AngleChoice(CalibrationProfile profile, RadioAxis[] axes)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _axes = axes ?? throw new ArgumentNullException(nameof(axes));
        }

        /// <summary>The switch, once bound; null until then.</summary>
        public SwitchWindow Result { get; private set; }

        /// <summary>What the pilot does now, in plain words.</summary>
        public string Prompt =>
            Result != null ? "ANGLE on " + Result.Where + "."
            : _refused != null ? "That is the " + (_refused == _profile.Arm ? "arm" : "restart") + " switch (" + _refused.Where
                + "). Flip it back, and use a switch on another channel for ANGLE."
            : "Flip the ANGLE switch on and leave it, or hold its button down.";

        /// <summary>What to check when no switch has moved for SwitchChoice.NoSwitchUs, likeliest first; else null.</summary>
        public string Help => Result == null && _tracks != null && _last - _moved >= SwitchChoice.NoSwitchUs
            ? "If the switch is already on, flip it off and back on.\n" +
              "If it still does nothing, the radio sends it on no channel. On the TX12: MDL → MIXES, pick an empty channel from CH5 " +
              "to CH8, set its Source to the switch, then press Bind again. A switch's middle position needs one of channels 5 to 8."
            : null;

        /// <summary>Takes one report, in arrival order.</summary>
        public void Feed(RadioReport r)
        {
            if (Result != null) return;
            bool first = _tracks == null;
            if (first)
            {
                _tracks = new Track[_axes.Length + Buttons];
                _moved = r.HostUs;
            }
            _last = r.HostUs;
            int best = 0;
            for (int i = 0; i < _tracks.Length; i++)
            {
                bool axis = i < _axes.Length;
                ArmControl control = axis ? ArmControl.Axis : ArmControl.Button;
                int index = axis ? i : i - _axes.Length;
                int v = axis ? r.Axes[i] : (int)((r.Buttons >> index) & 1);
                double range = axis ? _axes[i].Max - _axes[i].Min : 1;
                Track t = first ? _tracks[i] = new Track { At = v } : _tracks[i];
                if (first || Math.Max(t.Hi, v) - Math.Min(t.Lo, v) > CalibrationWizard.StillBand * range)
                {
                    t.Lo = t.Hi = v;
                    t.Since = r.HostUs;
                    t.Settled = false;
                }
                else
                {
                    t.Lo = Math.Min(t.Lo, v);
                    t.Hi = Math.Max(t.Hi, v);
                }

                double quarter = CalibrationWizard.ArmChange * range;
                bool free = Free(_profile, control, index);
                if (Math.Abs(v - t.At) >= quarter)
                {
                    ArmCalibration taken = Is(_profile.Arm, control, index) ? _profile.Arm : Is(_profile.Restart, control, index) ? _profile.Restart : null;
                    if (free || taken != null)
                    {
                        _moved = r.HostUs;
                        _refused = taken;
                    }
                }

                int place = (t.Lo + t.Hi) / 2;
                if (!t.Settled && r.HostUs - t.Since >= SettleUs)
                {
                    t.Settled = true;
                    t.At = place;
                    t.Places.Add(place);
                }
                if (!free || r.HostUs - t.Since < RestUs) continue;
                int other = t.Places.Count - 1;
                while (other >= 0 && Math.Abs(t.Places[other] - place) < quarter) other--;
                if (other < 0) continue;
                // A switch on several channels at once: the axis that moved most, and an axis before a button.
                int move = Math.Abs(t.Places[other] - place);
                if (axis ? move <= best : Result != null) continue;
                best = move;
                Result = axis ? Window(index, _axes[i], place, t.Places[other])
                    : new SwitchWindow { Control = control, Index = index, Low = place, High = place };
            }
        }

        /// <summary>On within a quarter of the distance from on to off about on, and on to the axis's end when on lies in
        /// the outer quarter of its range.</summary>
        static SwitchWindow Window(int index, RadioAxis axis, int on, int off)
        {
            int reach = (Math.Abs(on - off) + 3) / 4;
            double outer = CalibrationWizard.ArmChange * (axis.Max - axis.Min);
            return new SwitchWindow
            {
                Control = ArmControl.Axis,
                Index = index,
                Low = on - axis.Min <= outer ? axis.Min : on - reach,
                High = axis.Max - on <= outer ? axis.Max : on + reach,
            };
        }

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

        /// <summary>What must come before Bind, for the row; null when it can be pressed.</summary>
        public static string Blocked(bool connected, CalibrationProfile profile) =>
            !connected ? "connect the radio" : profile == null ? "calibrate the radio first" : null;

        /// <summary>The row's warning, or null: a button that is on while released was tapped, not held, or is a
        /// three-position switch's middle on a channel the radio sends as a button, where its low end reads the same.</summary>
        public static string Warning(SwitchWindow sw) => sw.Control == ArmControl.Button && sw.High == 0
            ? "ANGLE is on while the button is released. To have it on while pressed, press Bind and hold the button down. A " +
              "switch's middle position needs one of channels 5 to 8."
            : null;
    }
}
