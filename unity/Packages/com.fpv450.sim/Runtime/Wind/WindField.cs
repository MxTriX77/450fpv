using System;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Wind
{
    /// <summary>
    /// A level's preset (design 3 and 5, K§6.7, K§8.3, K§8.6): what the level fixes. Every number is labelled; the log
    /// header records each by name (LogHeader.PresetOf).
    /// </summary>
    public struct WindPreset
    {
        /// <summary>The model's name in the log header and the summary.</summary>
        public const string Model = "field";

        /// <summary>Severe's mean wind at the reference height, m/s (assumed, tuned until T0 passes, p7c-wind 1.5, on 10 seeds
        /// with the whole airframe): at 9.5 the harness's pooled |mean roll| reads 7.17° (6–12, P's 9) and Windy's 3.37°
        /// (3.1–6.1), its runs' mean crosswind 5.8 m/s. The derived 0.384 × 20.6 m/s = 7.9 (wind.md §5.3's ratio of P's
        /// crosswind to its airspeed, at the cruise on D-050's silhouette) is P's crosswind, not the strength: under K§8.5's
        /// start rule a run's mean crosswind is about 0.63 of the strength, and at 7.9 T0 reads 6.0, its floor, and Windy's
        /// 2.9. At 11.5 T0 reads P's 9.25 and the crosswind 7.3 m/s, inside PHY-17a's 6.5–8.5, but T5 field leaves its band
        /// (0.97 against 0.22–0.66) and the known-wrong models of T5 belt, T6a and T11b pass: 9.5 keeps them.</summary>
        public const double SevereCentre = 9.5;

        /// <summary>Windy's and Calm's centres as fractions of Severe's (derived, K§8.6: c = 0.5 and 0.15).</summary>
        public const double WindyFraction = 0.5, CalmFraction = 0.15;

        /// <summary>Windy's and Calm's centres, m/s (derived: 4.75 and 1.425).</summary>
        public const double WindyCentre = WindyFraction * SevereCentre, CalmCentre = CalmFraction * SevereCentre;

        /// <summary>Each band is its centre ± 25 % (derived, K§8.6), so no two overlap.</summary>
        public const double Band = 0.25;

        public WindLevel Level;

        /// <summary>The band the per-flight strength (the mean speed at the reference height) is drawn from, m/s.</summary>
        public double MeanLo, MeanHi;

        // ---- the mean profile (K§6.7 layer 1) ----

        /// <summary>The height the drawn strength is the mean at, m (assumed: the middle of the wind study's 20–50 m test
        /// band, wind.md §6.2, where clip P's crosswind was derived).</summary>
        public double ReferenceHeight;

        /// <summary>The cover's height, m (assumed: stubble and low crop, clip P's open fields; 1.3's wake grid brings
        /// the world's own). Below d + z0 the field is still.</summary>
        public double CoverHeight;

        /// <summary>d over the cover's height (published rule of thumb, K§6.7: d ≈ 0.67·h): the stubble's 0.2 m.</summary>
        public double DisplacementRatio;

        /// <summary>z0, m: the landscape's effective roughness, not the stubble's (published: Davenport–Wieringa class 4,
        /// "roughly open", z0 0.10 m: open farmland with low crops and obstacles such as tree rows at 20 heights or more
        /// apart, Wieringa 1992, Davenport et al. 2000, WMO-No. 8's table; recalled, not re-read). The field at 35 m answers
        /// to the fetch's kilometres upwind, clip P's farmland with its belts, so its u* and σ follow from them
        /// (D-060; hover-micro-motion.md §4 row 2). The stubble's own z0 ≈ 0.1·h = 0.03 m is the known-wrong.</summary>
        public double Roughness;

        /// <summary>The log law's top, m: above it the mean holds (assumed: the neutral surface layer's depth, about a
        /// tenth of a 1 km boundary layer).</summary>
        public double ProfileTop;

        /// <summary>The turbulence's taper over the ground, m: its amplitude grows from 0 at d to full at d + this (derived,
        /// p7c-wind design 16: the cover's roughness sublayer, z_w − d = c_w·(h_c − d), Raupach 1994's c_w 2 as CanopyFlow's,
        /// 0.198 m; the ground's blocking of the large eddies is the scales' law, HeightScaled. The one-scale field's 1 m was
        /// assumed: "the surface blocks the gusts within about a metre").</summary>
        public double TaperHeight;

        // ---- the turbulence (K§6.7 layer 2): von Kármán, as random Fourier modes ----

        /// <summary>σ_u/U = σ_v/U at every height (derived, SurfaceIntensity: the neutral surface layer's σ_u = 2.4·u*
        /// over the log law's u* = κ·U/ln((z_ref − d)/z0) at the reference height: 0.164 over class 4's z0 0.10 m; the
        /// stubble's 0.03 m gave 0.136, the first attempt's K§6.7 assumed 0.12–0.15).</summary>
        public double Intensity;

        /// <summary>σ_u/u* in the neutral surface layer, constant with height (published: Panofsky and Dutton 1984).</summary>
        public const double SurfaceSigmaU = 2.4;

        /// <summary>Von Kármán's constant (published).</summary>
        public const double Karman = 0.4;

        /// <summary>σ_w/u* in the neutral surface layer, constant with height (published: Panofsky and Dutton 1984; MOST's
        /// φ_w(0), Charrondière and Stiperski 2023, Table 1).</summary>
        public const double SurfaceSigmaW = 1.25;

        /// <summary>σ_w/σ_u (derived, design 16: the surface layer's 1.25/2.4 = 0.521 at every height; the one-scale field's
        /// 0.594 is MIL-HDBK-1797's low-altitude (0.177 + 0.000823·h)^0.4 at h = 35 m = 114.8 ft).</summary>
        public double VerticalRatio;

        /// <summary>The turbulence's scales follow the height (p7c-wind 1.5e, design 16): each open mode's amplitude at a
        /// point is von Kármán's at that point's own scales, HorizontalScaleAt and VerticalScaleAt. Off, the one-scale field
        /// (model 98's, OneScale(): HorizontalScale and VerticalScale at every height), the known-wrong.</summary>
        public bool HeightScaled;

        /// <summary>L_h/(z − d) and L_w/(z − d) (derived, design 16): von Kármán's isotropic scales that give its spectrum
        /// the neutral surface layer's σ (SurfaceSigmaU, SurfaceSigmaW) and Kaimal et al. (1972)'s inertial range,
        /// nS/u*² = 0.309·f^(−2/3) for u and 0.396 for w at f = n(z − d)/U (Kolmogorov's with ε = u*³/(κz)), so L ∝ σ³/ε:
        /// 3.132 and 0.470. Mann (1994)'s fit to Kaimal's spectra, 0.44 z in this form, agrees for w within 7 %.
        /// Above ProfileTop they hold, as the mean; below the cover's roughness sublayer the canopy top's scales floor them
        /// (CanopyScaleU and CanopyScaleW over CoverHeight).</summary>
        public double HorizontalScaleOverHeight, VerticalScaleOverHeight;

        /// <summary>L_u, m: the horizontal components' longitudinal integral scale in the one-scale field (derived:
        /// MIL-HDBK-1797's h / (0.177 + 0.000823·h)^1.2 at 35 m, inside K§6.7's 115–200 m), and in both fields the
        /// reference of the modes' longest wavenumber (LongestFraction). Isotropy gives L_v = L_u / 2 (the handbook's von
        /// Kármán form).</summary>
        public double HorizontalScale;

        /// <summary>L_w, m: the vertical component's in the one-scale field (derived: the handbook's 2·L_w = h in its von
        /// Kármán form, so the isotropic scale of w is h, at 35 m; K§6.7's "L_w ≈ the height").</summary>
        public double VerticalScale;

        /// <summary>The modes (assumed: about 34 per decade of wavenumber, so the drone's 0.1–40 Hz sees a near-normal sum;
        /// 128 to the 1 m cut, 138 to 0.5 m keeps the modes per e-fold, derived).</summary>
        public int Modes;

        /// <summary>The shortest wavelength, m (derived, D-060: twice a rotor's 0.254 m disc. The disc averages shorter
        /// eddies' inflow, and a hub's point sample of them would overstate what it feels; down to 2D the inertial range
        /// reaches the rotors' 0.32–0.45 m spacing, the per-rotor gradient that moves the camera above 4 Hz. The 1 m cut
        /// before it is the known-wrong: at the 20.6 m/s cruise it leaves the encounter's 20–30 Hz almost empty).</summary>
        public double ShortestWavelength;

        /// <summary>The longest scale as a fraction of the spectrum's knee: k_min = this / (1.339·L_u) (assumed: the
        /// energy below a quarter of the knee is 0.02 % of σ²).</summary>
        public double LongestFraction;

        // ---- the gusts' intermittency (w27-gusts design 2, WindCascade) ----

        /// <summary>μ, K62's intermittency exponent: ln ε_r has the variance μ·ln(L/r) (assumed 0.25, published 0.2–0.3:
        /// Anselmet, Gagne, Hopfinger and Antonia 1984; Frisch 1995; Katul, Parlange and Chu 1994 in the surface layer; recalled,
        /// not re-read). The open modes' lognormal cascade (WindCascade) carries it, the variance kept. 0 is the Gaussian field
        /// (model 117's, the known-wrong: WindSetup.Gaussian); the one-scale field is model 98's, Gaussian too.</summary>
        public double IntermittencyExponent;

        /// <summary>Each cascade step's multiplier field's plane waves (assumed: 4 make its two moments the lognormal's within
        /// 0.05 % of the variance, s⁴/N a step, and keep its cost near a third of the open modes').</summary>
        public int CascadeWaves;

        /// <summary>The cascade's root wavenumber times the point's scale (derived: von Kármán's energy spectrum peaks at
        /// (1.339·k·L)² = 12/5, so k·L = √2.4/1.339 = 1.157: the energy-containing eddies, which feed the cascade).</summary>
        public double CascadeRootOverScale;

        // ---- the wakes' eddies (K§6.7 layer 3, with 1.3's wake grid) ----

        /// <summary>The wakes' eddies' wavelengths over the obstacle's height (assumed: clip P's belt eddies 5–20 m apart,
        /// K§8.2, "the size of the trees", over the stand-in maple's 8.4 m; P's belt height is not measured).</summary>
        public double WakeEddyMin, WakeEddyMax;

        /// <summary>The wakes' eddies' plane waves (assumed, as 1.2's belt).</summary>
        public int WakeModes;

        // ---- a canopy strip's flow (p7c-wind 1.5, with WindSetup.Canopy) ----

        /// <summary>σ_u/u*, σ_v/u* and σ_w/u* at the canopy's top, u along the wind (recalled, not re-read in this task:
        /// the canopy-top ensemble of Raupach, Finnigan and Brunet (1996) and Finnigan (2000), σ_u/u* about 1.8–2.0,
        /// σ_v/u* about 1.5–1.7, σ_w/u* about 1.1; below the surface layer's 2.4, 1.9 and 1.25).</summary>
        public double CanopySigmaU, CanopySigmaV, CanopySigmaW;

        /// <summary>The canopy eddies' isotropic integral scales over h: the horizontal components' and w's (the first
        /// published, Finnigan, Shaw and Patton (2009): integral length scales of order h at the canopy's top; the second
        /// derived: w's streamwise scale about 0.3 h (Kruijt et al. 2000: 0.28 h from the shear length; Kaimal and
        /// Finnigan (1994)'s h/3, recalled) is the isotropic form's lateral scale, half its L).</summary>
        public double CanopyScaleU, CanopyScaleW;

        /// <summary>The canopy eddies' random Fourier modes (assumed: about 23 per decade over their 3.1 decades to the
        /// 0.5 m cut on the harness's 17.5 m strip; 64 to the 1 m cut, derived to keep the modes per e-fold).</summary>
        public int CanopyModes;

        /// <summary>The canopy eddies' convection velocity over U(h) (published: U_c ≈ 1.8·U(h), Finnigan, Shaw and Patton
        /// 2009, after Shaw et al. 1995).</summary>
        public double CanopyConvection;

        /// <summary>Below h every σ falls as (U(z)/U(h))^this (assumed: 0.5 halves σ_w at half height in a dense canopy,
        /// α ≈ 2.5–3, as the canopy ensembles show, recalled; local equilibrium would be 1).</summary>
        public double CanopyDecay;

        /// <summary>The blending height over h: the strip's surface layer meets the open field's mean there, and its
        /// eddies are gone (assumed: above the roughness sublayer's 1.4–2 h, a few canopy heights).</summary>
        public double BlendingHeights;

        /// <summary>The strip's edge blend over h: its flow grows from 0 at its edge to full this far inside (assumed:
        /// the canopy-scale eddies mix across an edge over about one canopy height).</summary>
        public double CanopyEdge;

        // ---- the direction (K§8.3, design 5) ----

        /// <summary>The meander's σ, degrees, its Ornstein–Uhlenbeck time constant, s, and its smoothing lag, s
        /// (assumed: K§8.3's starting values, which pass T0c in 1000 seed sets, wind_history_fixture.py).</summary>
        public double MeanderSigmaDeg, MeanderTau, MeanderLag;

        /// <summary>The shifts: their Poisson rate, per s, their size, degrees, either way, and their ramp, s; each
        /// returns towards the prevailing direction with the meander's time constant (assumed: K§8.3).</summary>
        public double ShiftRate, ShiftLoDeg, ShiftHiDeg, RampLo, RampHi;

        /// <summary>The history's horizon after the flight's start, s: past it the direction holds (assumed: T0c's 120 min,
        /// well past a pack's endurance).</summary>
        public int Horizon;

        WindPreset(WindLevel level, double centre)
        {
            Level = level;
            MeanLo = centre * (1 - Band);
            MeanHi = centre * (1 + Band);
            ReferenceHeight = 35;
            CoverHeight = 0.3;
            DisplacementRatio = 0.67;
            Roughness = 0.10;
            ProfileTop = 100;
            TaperHeight = CanopyFlow.Cw * (CoverHeight - DisplacementRatio * CoverHeight);
            Intensity = SurfaceIntensity(Roughness, DisplacementRatio * CoverHeight, ReferenceHeight);
            VerticalRatio = SurfaceSigmaW / SurfaceSigmaU;
            HeightScaled = true;
            HorizontalScaleOverHeight = 3.132;
            VerticalScaleOverHeight = 0.470;
            HorizontalScale = 167;
            VerticalScale = 35;
            Modes = 138;
            ShortestWavelength = 0.5;
            LongestFraction = 0.25;
            IntermittencyExponent = 0.25;
            CascadeWaves = 4;
            CascadeRootOverScale = DetMath.Sqrt(2.4) / WindField.Knee;
            WakeEddyMin = 0.6;
            WakeEddyMax = 2.4;
            WakeModes = 24;
            CanopySigmaU = 2.0;
            CanopySigmaV = 1.6;
            CanopySigmaW = 1.1;
            CanopyScaleU = 1.0;
            CanopyScaleW = 0.6;
            CanopyModes = 71;
            CanopyConvection = 1.8;
            CanopyDecay = 0.5;
            BlendingHeights = 3;
            CanopyEdge = 1;
            MeanderSigmaDeg = 30;
            MeanderTau = 120;
            MeanderLag = 30;
            ShiftRate = 1 / 300.0;
            ShiftLoDeg = 45;
            ShiftHiDeg = 120;
            RampLo = 10;
            RampHi = 30;
            Horizon = 7200;
        }

        /// <summary>A pilot's level's preset. Still and Steady have none.</summary>
        public static WindPreset Of(WindLevel level)
        {
            switch (level)
            {
                case WindLevel.Calm: return new WindPreset(level, CalmCentre);
                case WindLevel.Windy: return new WindPreset(level, WindyCentre);
                case WindLevel.Severe: return new WindPreset(level, SevereCentre);
                default: throw new ArgumentException("only Calm, Windy and Severe have a preset", nameof(level));
            }
        }

        /// <summary>σ_u/U at a reference height over a roughness z0 and a displacement d (m): 2.4·κ / ln((z_ref − d)/z0),
        /// the neutral surface layer's (derived).</summary>
        public static double SurfaceIntensity(double z0, double d, double referenceHeight) =>
            SurfaceSigmaU * Karman / DetMath.Log((referenceHeight - d) / z0);

        /// <summary>d, m.</summary>
        public double Displacement => DisplacementRatio * CoverHeight;

        /// <summary>The one-scale field of this preset (model 98's, design 16's known-wrong and the kept audits' field):
        /// HorizontalScale and VerticalScale at every height, σ_w/σ_u MIL-HDBK-1797's at 35 m (0.594), the 1 m taper, Gaussian.</summary>
        public WindPreset OneScale()
        {
            WindPreset p = this;
            p.HeightScaled = false;
            p.VerticalRatio = 0.594;
            p.TaperHeight = 1;
            p.IntermittencyExponent = 0;
            return p;
        }

        /// <summary>The Gaussian field of this preset (w27-gusts design 2's known-wrong, model 117's turbulence): the cascade off.</summary>
        public WindPreset Gaussian()
        {
            WindPreset p = this;
            p.IntermittencyExponent = 0;
            return p;
        }

        /// <summary>The scales' floor, m (design 16: the cover's canopy-top eddies, CanopyScaleU and CanopyScaleW times
        /// CoverHeight, in its roughness sublayer).</summary>
        public double HorizontalFloor => CanopyScaleU * CoverHeight;

        /// <summary>The vertical scale's floor, m.</summary>
        public double VerticalFloor => CanopyScaleW * CoverHeight;

        /// <summary>The horizontal components' isotropic scale at a height over the ground, m: HorizontalScaleOverHeight·(z − d),
        /// z held at ProfileTop, floored at HorizontalFloor; the one-scale field's HorizontalScale at every height.</summary>
        public double HorizontalScaleAt(double height) => HeightScaled
            ? DetMath.Max(HorizontalScaleOverHeight * (DetMath.Min(height, ProfileTop) - Displacement), HorizontalFloor) : HorizontalScale;

        /// <summary>The vertical component's isotropic scale at a height over the ground, m (as HorizontalScaleAt).</summary>
        public double VerticalScaleAt(double height) => HeightScaled
            ? DetMath.Max(VerticalScaleOverHeight * (DetMath.Min(height, ProfileTop) - Displacement), VerticalFloor) : VerticalScale;

        internal void Check()
        {
            if (!(MeanLo > 0 && MeanHi >= MeanLo) || !(CoverHeight > 0) || !(Roughness > 0) || !(DisplacementRatio >= 0)
                || !(ReferenceHeight > Displacement + Roughness) || !(ProfileTop >= ReferenceHeight) || !(TaperHeight > 0)
                || !(Intensity >= 0) || !(VerticalRatio >= 0) || !(HorizontalScale > 0) || !(VerticalScale > 0) || Modes < 1
                || !(HorizontalScaleOverHeight > 0) || !(VerticalScaleOverHeight > 0)
                || !(ShortestWavelength > 0) || !(LongestFraction > 0) || !(WakeEddyMin > 0 && WakeEddyMax >= WakeEddyMin) || WakeModes < 1
                || !(IntermittencyExponent >= 0 && IntermittencyExponent <= 0.5)
                || IntermittencyExponent > 0 && (!HeightScaled || CascadeWaves < 1 || CascadeWaves > 64 || !(CascadeRootOverScale > 0))
                || !(CanopySigmaU >= 0) || !(CanopySigmaV >= 0) || !(CanopySigmaW >= 0) || !(CanopyScaleU > 0) || !(CanopyScaleW > 0)
                || CanopyModes < 1 || !(CanopyConvection >= 0) || !(CanopyDecay >= 0) || !(BlendingHeights > 2) || !(CanopyEdge > 0)
                || !(MeanderSigmaDeg >= 0) || !(MeanderTau > 0)
                || !(MeanderLag > 0) || !(ShiftRate > 0) || !(ShiftLoDeg >= 0 && ShiftHiDeg >= ShiftLoDeg)
                || !(RampLo > 0 && RampHi >= RampLo) || Horizon < 1)
                throw new ArgumentException("the wind preset is out of its bounds");
        }
    }

    /// <summary>
    /// The wind field (p7c-wind 1.4, design 3 and 5, K§6.7, K§8.3, PHY-13): a pure function of the flight's time and a
    /// world point, given the ground under the body, so it holds no state of its own between steps and a flight
    /// replays it from its seed. Its layers, sampled at each rotor's hub, the body's centre of pressure and the coil:
    /// - **The direction** (K§8.3, wind_history_fixture.py's model step for step at 1 Hz): the prevailing bearing drawn
    ///   per flight (uniform, wind.direction), an Ornstein–Uhlenbeck meander (wind.meander: one near-normal draw per
    ///   second) through a first-order lag, scaled to its σ, and Poisson shifts (wind.shift: the gap, size, side and
    ///   ramp of each), each a linear ramp then an exponential return. Built at the flight's start for Horizon seconds
    ///   from StartSecond, from 10 meander time constants before the history's start; between seconds the mean wind's
    ///   velocity is linear and its drift (the integral) exact.
    /// - **The mean profile:** the drawn strength U (wind.strength, uniform in the level's band) at the reference
    ///   height, scaled by the log law ln((z − d)/z0) / ln((z_ref − d)/z0), z the height over the ground under the
    ///   point (w7-farmland-wind 1.1: each rotor's, the body's, each fiber node's own, At(point, ground)), z0 the
    ///   landscape's and d the cover's, held above ProfileTop, 0 at and below d + z0 (inside the cover). Horizontal over
    ///   a plane; over a terrain the hills (HillFlow, linear theory) speed it up and turn it with the ground, and a step's
    ///   lee separates (InLee).
    /// - **The turbulence:** von Kármán's isotropic spectrum E(k) = C·σ²·(k/k_e)^4 / (1 + (k/k_e)²)^(17/6),
    ///   k_e = 1/(1.339·L), C·k_e·½B(5/2, 1/3) = 1.5 (so ∫E = 1.5·σ² and its 1-D spectra are MIL-HDBK-1797's), as
    ///   Modes random Fourier modes in log-spaced bands from k_min to 2π/ShortestWavelength: per mode a wavenumber
    ///   uniform in its band, a direction uniform on the sphere, a polarisation across it (so each mode carries
    ///   vorticity) at a uniform angle and a uniform phase, from wind.turbulence's draws 5·n to 5·n + 4 (counter-based).
    ///   Its horizontal part has the amplitude 2·√(band energy) of σ_u and L_u, its vertical part that of σ_w and L_w, at
    ///   the point's own scales (p7c-wind 1.5e, design 16, WindPreset.HeightScaled: L ∝ z − d from the surface layer's σ
    ///   and Kaimal's inertial range, floored by the cover's canopy-top eddies; the one-scale field, WindSetup.OneScale,
    ///   holds the handbook's at 35 m everywhere). The bands are log-spaced with one ratio, so a band's energy at a scale is
    ///   a function of the band's index plus the scale's log over the band step: one table of the unit band amplitude on
    ///   that grid, read and interpolated at index m + s, s from the profile's own log. Frozen and advected with the mean
    ///   wind (Taylor): the phase is κ·(x − X(t)) + φ, X(t) the drift. Each component is bounded by the largest sum of its
    ///   modes' amplitudes at any height (Bound). Tapered to 0 at d over TaperHeight. Intermittent (w27-gusts design 2,
    ///   WindCascade): each mode's horizontal and vertical amplitude times its octave's lognormal multiplier below the point's
    ///   own scale's root, of unit mean square, drifting with the modes (wind.cascade's draws); IntermittencyExponent 0 is model
    ///   117's Gaussian sum, bit for bit.
    /// - **The wakes** (p7c-wind 1.5), when the setup has obstacles (WakeLayout): 1.3's wake grid of them on its worker
    ///   (WakeGridWorker), stepped with the direction's bearing at each step and sampled at each point at its height over
    ///   the ground under the body. Its speed scales the mean along the wind (below 0 the flow reverses); its turbulence
    ///   T is the local σ over the open field's: the open modes stay, and wake eddies at the obstacle's scale carry the
    ///   rest, √(T² − 1)·σ_u, tapered as the open modes. The eddies are WakeModes plane waves u = a·ĉ·cos(κ̂·(x − X(t))·2π
    ///   / (λ·H) + φ), κ̂ uniform on the sphere, ĉ across it (vorticity, no divergence) at a uniform angle, λ uniform in
    ///   WakeEddyMin–WakeEddyMax, φ uniform (wind.wake's draws 5·m to 5·m + 4, counter-based), a = √(6/WakeModes), so each
    ///   component has unit σ; H is the sample's ObstacleHeight. Frozen and advected with the drift, as the open modes.
    /// - **Wooded strips' canopy flow** (p7c-wind 1.5, CanopyFlow), when the setup has them: inside a strip and below its
    ///   blending height, the canopy's mean profile blended in by the plan weight w, the open modes scaled by
    ///   1 − w·(1 − r), r the canopy's fall of σ below its top, and its own eddies by r·√(w·layer). With wakes too (a
    ///   map's, MapWind: the belt's plants are the strips and, for its lee, one porous obstacle per strip, never their
    ///   own volumes), the point is shared once: the canopy takes w of the mean, U·(w·U_c(z)/U + (1 − w)·P(z)·s), P the
    ///   open profile and s the wake grid's speed, and the wake eddies carry √(1 − w) of their excess. Outside every
    ///   strip, or above its blending height, the wakes alone.
    /// - **The wind inside a cut** (p7c-wind 1.10, design 10, D-071; Cavity, CutFrame), when the setup has cuts: where the
    ///   body's origin lies in a cut's opening (the world's own: within the cut's reach, the ground under it below the
    ///   lip), the step's frame is that cut's. Above the lip the field takes the lip as its ground (its profile, wakes and
    ///   canopy), never the floor. Below it, in an open cut, the cut's own cavity flow, D its depth at the centre line, driven
    ///   by the field's mean at h_o = min(W, 1.5·D) over the lip at the origin (with its wakes and canopy share), with the
    ///   field's fluctuation at the point, each part tapered, boosted and shared as at h_o, times τ·Λ; under a covered
    ///   cut's roof, and in the walls, still air. Elsewhere the field as before, bit for bit.
    /// - **A gust front** (GustFront), only when the setup has one.
    /// - **The Severe thunderstorm** (w23-storm-and-rain design 2, D-146; StormWind), only when the flight has one: the
    ///   direction history's speed is the storm's slow speed in place of the drawn strength (bursts, half-strength spells and
    ///   lulls, its mean MeanRise over the strength and its top GustRise over it) and its bearing gains the storm's turn, so
    ///   the mean, its drift and every layer that scales the mean follow the storm by their own laws; the fluctuations (the
    ///   open modes, the wake eddies, a strip's eddies, a cut's share) are multiplied by the gain, the storm's speed over the
    ///   strength, with the taper (thunderstorm records' turbulence is the boundary layer's about the slow mean). Without a
    ///   storm the gain is exactly 1 and the field is the level's own, bit for bit.
    /// Randomness enters only the wind's velocity, a physical parameter, and reaches the body only through the drag and
    /// rotor forces (flight-randomness): never the pose. Begin fixes a step's frame (its time, the drift, each mode's
    /// phase offset, the ground, a cut's frame); At answers for that frame. Zero allocations after the constructor.
    /// </summary>
    public sealed partial class WindField : IDisposable
    {
        const double Dt = 0.001; // FlightCore.Dt
        const double DegToRad = 0.017453292519943295;
        const double Pi = 3.141592653589793;
        const double TwoPi = 6.283185307179586;

        /// <summary>½·B(5/2, 1/3) = ∫₀^∞ x⁴/(1 + x²)^(17/6) dx (derived: ½·Γ(5/2)·Γ(1/3)/Γ(17/6)).</summary>
        public const double SpectrumIntegral = 1.0325159139214712;

        /// <summary>The von Kármán knee's constant (published, MIL-HDBK-1797): k_e = 1/(1.339·L).</summary>
        public const double Knee = 1.339;

        public readonly WindSetup Setup;
        public readonly WindPreset Preset;

        /// <summary>The prevailing bearing the wind blows from, degrees, and its strength at the reference height, m/s
        /// (the per-flight draws); for Steady its fixed bearing and speed.</summary>
        public readonly double FromDeg, MeanSpeed;

        /// <summary>σ_u = σ_v and σ_w, m/s.</summary>
        public readonly double SigmaH, SigmaV;

        /// <summary>Each turbulence component's bound, m/s: the sum of its modes' amplitudes.</summary>
        public readonly Double3 Bound;

        /// <summary>The Severe thunderstorm's wind this flight carries (w23-storm-and-rain design 2), or null without one.
        /// MeanSpeed stays the chosen wind's drawn strength; the storm's speed at a second is StrengthAt.</summary>
        public readonly StormWind Storm;

        // The storm's gain per second of the history (its slow speed over MeanSpeed), or null without a storm; the step's own.
        readonly double[] _gainAt;
        double _gain = 1;

        readonly bool _level;
        readonly Double3 _steady;
        readonly long _onsetStep; // Steady only: the onset, in steps (0: blowing from the start)
        readonly double _z0, _d, _logRef, _top;

        // The direction history from the flight's start, per second: the bearing, the mean wind's velocity at the
        // reference height (X, Z) and its drift since the start (X, Z).
        readonly double[] _fromDeg, _vx, _vz, _cx, _cz;

        // The turbulence's modes: wave vector (rad/m), amplitude (m/s, world; the one-scale field's), phase (rad); each step's
        // phase offset.
        readonly Double3[] _wave, _amp;
        readonly double[] _phase, _offset;

        // The scales with height (design 16): each mode's polarization times σ (σ_u, σ_w, σ_u), the unit band amplitude on
        // the bands' log grid from the smallest scale, and a point's grid offset s = max(λ·_perStep + a, b) per component,
        // λ the profile's log, clamped to the table's top.
        readonly bool _scaled;
        readonly Double3[] _pol;
        readonly double[] _unit, _rise; // the table and each row's rise to the next
        readonly double _perStep, _hA, _hB, _wA, _wB, _sTop;

        // The open modes' intermittency (w27-gusts design 2), or null for the Gaussian field (μ 0, or the one-scale field).
        readonly WindCascade _cascade;

        // The wakes: the worker and the eddies' unit wave directions, 2π/λ over H, unit amplitudes, phases and each step's
        // offset −κ̂·X(t).
        readonly WakeGridWorker _wakes;
        readonly Double3[] _eddyDir, _eddyAmp;
        readonly double[] _eddyScale, _eddyPhase, _eddyOffset;
        readonly GustFront _front;

        // The wooded strips' canopy layers (p7c-wind 1.5), or null.
        readonly CanopyFlow[] _canopies;

        // The terrain's hills and steps (w7-farmland-wind 1.1), or null over a plane.
        readonly HillFlow _hills;

        // The cuts (p7c-wind 1.10), or null; in a cut's frame the fluctuation's shares at the drive's height: the open
        // modes', a strip's eddies' (with the strip), and the wake eddies' (with 1 over the obstacle's height).
        readonly CutFrame _cuts;
        CanopyFlow _cutStrip;
        double _cutOpen, _cutCanopy, _cutWake, _cutWakeInv, _cutLambda;

        // The step's frame (Begin).
        double _t, _ground;
        bool _still; // a steady wind before its onset
        Double3 _mean, _drift, _origin;

        /// <summary>The wind of a flight with this setup, its per-flight draws made from random (at the flight's start).</summary>
        public WindField(in WindSetup setup, FlightRandom random) : this(setup, random, PresetFor(setup.Level), null) { }

        /// <summary>The same over a terrain's hills (HillFlow; null over a plane): a pilot's level carries them, Still and Steady
        /// air never read the ground.</summary>
        public WindField(in WindSetup setup, FlightRandom random, HillFlow hills) : this(setup, random, PresetFor(setup.Level), hills) { }

        /// <summary>The same with a preset of the caller's (a test's known-wrong field); the log records the level's own.</summary>
        public WindField(in WindSetup setup, FlightRandom random, in WindPreset preset) : this(setup, random, preset, null) { }

        /// <summary>The same with a preset of the caller's over a terrain's hills, built for the preset's profile. A setup that
        /// says OneScale flies that preset's one-scale field (WindPreset.OneScale, model 98's).</summary>
        public WindField(in WindSetup setup, FlightRandom random, in WindPreset given, HillFlow hills) : this(setup, random, given, hills, null) { }

        /// <summary>A pilot's level over a terrain's hills (null over a plane) in the Severe thunderstorm (StormWind, with the
        /// storm's preset), or without one (storm null): what a flight builds (FlightCore, from its rain).</summary>
        public WindField(in WindSetup setup, FlightRandom random, HillFlow hills, StormPreset storm) : this(setup, random, PresetFor(setup.Level), hills, storm) { }

        /// <summary>The same with a preset of the caller's and a storm of the caller's (null for none); a storm needs a pilot's
        /// level.</summary>
        public WindField(in WindSetup setup, FlightRandom random, in WindPreset given, HillFlow hills, StormPreset storm)
        {
            bool level = setup.Level != WindLevel.Still && setup.Level != WindLevel.Steady;
            WindPreset preset = setup.OneScale && level ? given.OneScale() : given;
            if (setup.Gaussian && level) preset = preset.Gaussian();
            Setup = setup;
            Preset = preset;
            if (storm != null && !level) throw new ArgumentException("a storm needs a pilot's level", nameof(storm));
            _front = setup.Front?.Checked();
            if ((setup.Wakes != null || setup.Canopies != null || setup.Cuts != null) && (setup.Level == WindLevel.Still || setup.Level == WindLevel.Steady))
                throw new ArgumentException("wakes, a canopy and cuts need a pilot's level", nameof(setup));
            if (setup.StartSecond != 0 && (setup.Level == WindLevel.Still || setup.Level == WindLevel.Steady))
                throw new ArgumentException("a start second needs a pilot's level", nameof(setup));
            switch (setup.Level)
            {
                case WindLevel.Still:
                    return;
                case WindLevel.Steady:
                    if (!(setup.SteadySpeed >= 0)) throw new ArgumentException("a steady wind's speed is 0 or more", nameof(setup));
                    FromDeg = setup.SteadyFromDeg;
                    MeanSpeed = setup.SteadySpeed;
                    _steady = Toward(FromDeg, MeanSpeed);
                    if (!(setup.SteadyOnsetSeconds >= 0)) throw new ArgumentException("a steady wind's onset is 0 s or later", nameof(setup));
                    _onsetStep = (long)(setup.SteadyOnsetSeconds / Dt + 0.5);
                    return;
            }
            if (random == null) throw new ArgumentNullException(nameof(random));
            preset.Check();
            if (setup.StartSecond < 0 || setup.StartSecond > preset.Horizon)
                throw new ArgumentException("the start second is 0 to the preset's horizon", nameof(setup));
            _level = true;
            if (hills != null && !(hills.Roughness == preset.Roughness && hills.Displacement == preset.Displacement && hills.Top == preset.ProfileTop))
                throw new ArgumentException("the hills were built for another profile", nameof(hills));
            _hills = hills;
            SeedStream direction = random.Open("wind.direction");
            FromDeg = random.Draw(ref direction, "wind.from_deg", 0, 360);
            SeedStream strength = random.Open("wind.strength");
            MeanSpeed = random.Draw(ref strength, "wind.mean_speed_m_s", preset.MeanLo, preset.MeanHi);

            // The profile.
            _z0 = preset.Roughness;
            _d = preset.Displacement;
            _top = preset.ProfileTop;
            _logRef = DetMath.Log((preset.ReferenceHeight - _d) / _z0);

            // The direction history.
            int n = preset.Horizon + 1;
            _fromDeg = new double[n];
            _vx = new double[n];
            _vz = new double[n];
            _cx = new double[n];
            _cz = new double[n];
            double[] deviation = Deviation(random, preset, setup.StartSecond);
            if (storm != null)
            {
                // The Severe thunderstorm (w23-storm-and-rain design 2): its slow speed in place of the drawn strength and its
                // turn on the bearing, second by second; the fluctuations' gain is that speed over the strength.
                Storm = new StormWind(storm, random, MeanSpeed, setup.StartSecond, preset.Horizon);
                _gainAt = new double[n];
            }
            for (int i = 0; i < n; i++)
            {
                _fromDeg[i] = FromDeg + deviation[i];
                double speed = MeanSpeed;
                if (Storm != null)
                {
                    _fromDeg[i] += Storm.TurnDegAt(i);
                    speed = Storm.SpeedAt(i);
                    _gainAt[i] = speed / MeanSpeed;
                }
                Double3 v = Toward(_fromDeg[i], speed);
                _vx[i] = v.X;
                _vz[i] = v.Z;
                if (i == 0) continue;
                _cx[i] = _cx[i - 1] + 0.5 * (_vx[i - 1] + _vx[i]);
                _cz[i] = _cz[i - 1] + 0.5 * (_vz[i - 1] + _vz[i]);
            }

            // The turbulence's modes.
            SigmaH = preset.Intensity * MeanSpeed;
            SigmaV = SigmaH * preset.VerticalRatio;
            SeedStream turbulence = random.Open("wind.turbulence");
            int modes = preset.Modes;
            _scaled = preset.HeightScaled;
            _wave = new Double3[modes];
            if (_scaled) _pol = new Double3[modes];
            else _amp = new Double3[modes];
            _phase = new double[modes];
            _offset = new double[modes];
            double kMin = preset.LongestFraction / (Knee * preset.HorizontalScale), kMax = TwoPi / preset.ShortestWavelength;
            double ratio = kMax / kMin, bound0 = 0, bound1 = 0, bound2 = 0;
            for (int m = 0; m < modes; m++)
            {
                double ka = kMin * DetMath.Exp(DetMath.Log(ratio) * m / modes), kb = kMin * DetMath.Exp(DetMath.Log(ratio) * (m + 1) / modes);
                ulong i = (ulong)m * 5;
                double k = ka + (kb - ka) * Unit(turbulence, i);
                double z = 2 * Unit(turbulence, i + 1) - 1, r = DetMath.Sqrt(1 - z * z);
                DetMath.SinCos(TwoPi * Unit(turbulence, i + 2), out double sin, out double cos);
                var dir = new Double3(r * cos, z, r * sin);
                _wave[m] = dir * k;
                Double3 c = Across(dir, Unit(turbulence, i + 3));
                _phase[m] = TwoPi * Unit(turbulence, i + 4);
                if (_scaled)
                {
                    _pol[m] = new Double3(SigmaH * c.X, SigmaV * c.Y, SigmaH * c.Z);
                    continue;
                }
                double ah = 2 * DetMath.Sqrt(BandEnergy(ka, kb, SigmaH, preset.HorizontalScale));
                double aw = 2 * DetMath.Sqrt(BandEnergy(ka, kb, SigmaV, preset.VerticalScale));
                _amp[m] = new Double3(ah * c.X, aw * c.Y, ah * c.Z);
                bound0 += DetMath.Abs(_amp[m].X);
                bound1 += DetMath.Abs(_amp[m].Y);
                bound2 += DetMath.Abs(_amp[m].Z);
            }
            if (_scaled)
            {
                // The unit band amplitude on the bands' own log grid from the smallest scale (design 16): band m at the scale
                // lo·e^(s·Δ) has the energy of band m + s at lo, Δ the bands' log step, so one table serves every mode at every
                // height; a point's s is the profile's log over Δ plus the law's offset, or the floor's (WindPreset.*ScaleAt).
                double step = DetMath.Log(ratio) / modes, lo = DetMath.Min(preset.HorizontalFloor, preset.VerticalFloor);
                _perStep = 1 / step;
                _hA = DetMath.Log(preset.HorizontalScaleOverHeight * _z0 / lo) * _perStep;
                _hB = DetMath.Log(preset.HorizontalFloor / lo) * _perStep;
                _wA = DetMath.Log(preset.VerticalScaleOverHeight * _z0 / lo) * _perStep;
                _wB = DetMath.Log(preset.VerticalFloor / lo) * _perStep;
                double lambdaTop = DetMath.Log((_top - _d) / _z0);
                _sTop = DetMath.Max(DetMath.Max(lambdaTop * _perStep + _hA, _hB), DetMath.Max(lambdaTop * _perStep + _wA, _wB));
                int rows = (int)_sTop + 1;
                _unit = new double[modes + rows];
                for (int j = 0; j < _unit.Length; j++)
                {
                    double ka = kMin * DetMath.Exp(DetMath.Log(ratio) * j / modes), kb = kMin * DetMath.Exp(DetMath.Log(ratio) * (j + 1) / modes);
                    _unit[j] = 2 * DetMath.Sqrt(BandEnergy(ka, kb, 1, lo));
                }
                _rise = new double[_unit.Length];
                for (int j = 0; j + 1 < _unit.Length; j++) _rise[j] = _unit[j + 1] - _unit[j];
                if (preset.IntermittencyExponent > 0)
                {
                    // The open modes' cascade (w27-gusts design 2) on the table's rows: a row is the bands' log step of scale,
                    // and the top row's scale is the largest, the cascade's root octave.
                    SeedStream cascade = random.Open("wind.cascade");
                    _cascade = new WindCascade(cascade, _wave, preset.IntermittencyExponent, preset.CascadeWaves, preset.CascadeRootOverScale,
                        lo * DetMath.Exp(_sTop * step), _sTop, step / DetMath.Log(2));
                }
                // Each component's bound: the largest sum of its modes' amplitudes at any grid row (an interpolated row's sum
                // lies between its neighbours'); with the cascade, over each row and the next, each mode's larger amplitude
                // times its largest multiplier for the next row's root (the larger scale's, the longer cascade: WindCascade.Most).
                for (int j = 0; j < rows; j++)
                {
                    double x = 0, y = 0, w = 0;
                    for (int m = 0; m < modes; m++)
                    {
                        double a = _unit[m + j];
                        if (_cascade != null) a = DetMath.Max(a, _unit[m + j + 1]) * _cascade.Most(m, _cascade.Place(j + 1));
                        x += DetMath.Abs(a * _pol[m].X);
                        y += DetMath.Abs(a * _pol[m].Y);
                        w += DetMath.Abs(a * _pol[m].Z);
                    }
                    bound0 = DetMath.Max(bound0, x);
                    bound1 = DetMath.Max(bound1, y);
                    bound2 = DetMath.Max(bound2, w);
                }
            }
            Bound = new Double3(bound0, bound1, bound2);
            if (setup.Canopies != null)
            {
                if (setup.Canopies.Length == 0) throw new ArgumentException("a setup's strips are null or at least one", nameof(setup));
                SeedStream canopy = random.Open("wind.canopy");
                _canopies = new CanopyFlow[setup.Canopies.Length];
                for (int i = 0; i < _canopies.Length; i++)
                    _canopies[i] = new CanopyFlow(setup.Canopies[i], preset, FromDeg, MeanSpeed, Profile, SigmaH, SigmaV, canopy);
            }
            if (setup.Cuts != null)
            {
                if (setup.Cuts.Length == 0) throw new ArgumentException("a setup's cuts are null or at least one", nameof(setup));
                _cuts = new CutFrame(setup.Cuts);
            }
            if (setup.Wakes == null) return;

            // The wakes (p7c-wind 1.5): the grid for the history's first bearing (the last flight's copy when it had the
            // same obstacles and bearing, WakeGridCache), and the eddies from the counter-based stream wind.wake.
            WakeLayout layout = setup.Wakes.Checked();
            SeedStream wake = random.Open("wind.wake");
            int ne = preset.WakeModes;
            _eddyDir = new Double3[ne];
            _eddyAmp = new Double3[ne];
            _eddyScale = new double[ne];
            _eddyPhase = new double[ne];
            _eddyOffset = new double[ne];
            double unit = DetMath.Sqrt(6.0 / ne);
            for (int m = 0; m < ne; m++)
            {
                ulong i = (ulong)m * 5;
                double z = 2 * Unit(wake, i) - 1, r = DetMath.Sqrt(1 - z * z);
                DetMath.SinCos(TwoPi * Unit(wake, i + 1), out double sin, out double cos);
                var k = new Double3(r * cos, z, r * sin);
                _eddyDir[m] = k;
                _eddyScale[m] = TwoPi / (preset.WakeEddyMin + (preset.WakeEddyMax - preset.WakeEddyMin) * Unit(wake, i + 2));
                _eddyAmp[m] = Across(k, Unit(wake, i + 3)) * unit;
                _eddyPhase[m] = TwoPi * Unit(wake, i + 4);
            }
            _wakes = WakeGridCache.Worker(layout, _fromDeg[0], Threads);
        }

        /// <summary>Stops the wake grid's worker and the batch's, if the flight has them.</summary>
        public void Dispose()
        {
            _wakes?.Dispose();
            _batch?.Dispose();
        }

        WindBatch _batch;

        /// <summary>
        /// The field's batch worker (WindBatch), started at the first call with its capacity, the same one after: a flight
        /// evaluates its line's nodes' wind on it (p7d-tether 1.13). Dispose stops it.
        /// </summary>
        public WindBatch Batch(int capacity) => _batch ??= new WindBatch(this, capacity, Threads);

        /// <summary>The host's thread policy the flight flies under, read once as the field is made (HostThreads.Current,
        /// r2-flight-threads 2.02): its workers', its flight thread's and its log's.</summary>
        public readonly HostThreads Threads = HostThreads.Current;

        /// <summary>The wake grid's worker, or null without wakes.</summary>
        public WakeGridWorker Wakes => _wakes;

        static WindPreset PresetFor(WindLevel level) =>
            level == WindLevel.Still || level == WindLevel.Steady ? default : WindPreset.Of(level);

        /// <summary>A pilot's level: the field has a profile, so the core gives Begin the ground under the body.</summary>
        public bool HasProfile => _level;

        /// <summary>The bearing the wind blows from at second i of the flight's history (its prevailing direction with
        /// the meander and the shifts, K§8.3), degrees, not wrapped; past the horizon its last.</summary>
        public double FromDegAt(int second)
        {
            if (!_level) return FromDeg;
            return _fromDeg[second < 0 ? 0 : second >= _fromDeg.Length ? _fromDeg.Length - 1 : second];
        }

        /// <summary>
        /// Fixes the frame of the step that starts at `step`: its time, the mean wind at the reference height and its
        /// drift, each mode's phase offset, the body's origin (world) and the ground's height under it (m: over a hole the
        /// soil's, FlightWorld.SoilUnder; −∞ for no ground under it, which the field takes as sheltered).
        /// </summary>
        public void Begin(long step, in Double3 origin, double ground)
        {
            _t = step * Dt;
            _origin = origin;
            _ground = ground;
            if (!_level)
            {
                // A steady wind with an onset blows over the step that ends at it and every one after (p7b-airframe 1.3c's
                // gust step: the stand-in's gust carried −Mean until then).
                _still = step + 1 < _onsetStep;
                return;
            }
            long last = _vx.Length - 1, i = step / 1000;
            double f = (step - i * 1000) * Dt;
            if (i >= last)
            {
                f += i - last;
                i = last;
            }
            int j = (int)i, k = j < last ? j + 1 : j;
            double ax = _vx[k] - _vx[j], az = _vz[k] - _vz[j];
            _mean = new Double3(_vx[j] + ax * f, 0, _vz[j] + az * f);
            _drift = new Double3(_cx[j] + (_vx[j] + 0.5 * ax * f) * f, 0, _cz[j] + (_vz[j] + 0.5 * az * f) * f);
            if (_gainAt != null) _gain = _gainAt[j] + (_gainAt[k] - _gainAt[j]) * f; // a storm's (1 without one)
            for (int m = 0; m < _wave.Length; m++)
                _offset[m] = _phase[m] - (_wave[m].X * _drift.X + _wave[m].Z * _drift.Z);
            _cascade?.Begin(_drift);
            if (_canopies != null) foreach (CanopyFlow c in _canopies) c.Begin(_drift);
            if (_wakes != null)
            {
                _wakes.Step(step, _fromDeg[j] + (_fromDeg[k] - _fromDeg[j]) * f);
                for (int m = 0; m < _eddyDir.Length; m++)
                    _eddyOffset[m] = -(_eddyDir[m].X * _drift.X + _eddyDir[m].Z * _drift.Z);
            }
            if (_cuts != null) BeginCut(origin, ground);
        }

        // A cut's frame (design 10): where the origin lies in a cut's opening the lip is the field's ground above it, and an
        // open cut's drive is the field's mean at h_o over the lip at the origin, its fluctuation's shares read there too
        // (Air's rules at that height: the profile's taper, a strip's plan weight and decay, the wake grid's speed and boost).
        void BeginCut(in Double3 origin, double ground)
        {
            if (!_cuts.Locate(origin.X, origin.Z, ground)) return;
            _ground = _cuts.Lip;
            if (_cuts.Covered) return;
            double h = DetMath.Min(_cuts.Width, Cavity.DriveHeightOverDepth * _cuts.Depth);
            if (!(h - _d > _z0))
            {
                _cuts.Drive(default, h, _d, _z0, false); // a slit inside the cover's still layer has no drive
                return;
            }
            var at = new Double3(origin.X, _ground + h, origin.Z);
            double lambda = Log(h), profile = lambda / _logRef, taper = _gain * DetMath.Min(1, (h - _d) / Preset.TaperHeight), speed;
            _cutLambda = lambda; // the open modes' scales at the drive's height, as their shares
            _cutStrip = null;
            _cutOpen = taper;
            _cutCanopy = _cutWake = _cutWakeInv = 0;
            CanopyFlow c = null;
            double w = 0;
            if (_canopies != null)
                foreach (CanopyFlow strip in _canopies)
                {
                    if (!(h < strip.BlendingHeight)) continue;
                    double ws = strip.Weight(at);
                    if (ws > w) { w = ws; c = strip; }
                }
            WakeSample b = default;
            if (_wakes != null) _wakes.Sample(at.X, at.Z, h, out b);
            if (w > 0)
            {
                double r = c.Decay(h);
                _cutStrip = c;
                _cutOpen = taper * (1 - w * (1 - r));
                _cutCanopy = taper * r * DetMath.Sqrt(w * c.Layer(h));
                speed = _wakes == null ? profile + w * (c.Speed(h) / MeanSpeed - profile) : (1 - w) * profile * b.Speed + w * (c.Speed(h) / MeanSpeed);
            }
            else speed = _wakes == null ? profile : profile * b.Speed;
            double b2 = b.Turbulence * b.Turbulence - 1;
            if (_wakes != null && b2 > 0 && b.ObstacleHeight > 0)
            {
                _cutWake = DetMath.Sqrt(b2) * SigmaH * (taper * DetMath.Sqrt(1 - w));
                _cutWakeInv = 1 / b.ObstacleHeight;
            }
            _cuts.Drive(Hill(_mean * speed, at.X, at.Z, lambda), h, _d, _z0, true);
        }

        /// <summary>The step's cut frame (design 10), or null without cuts: whether the origin lies in an opening, and the
        /// frame's lip, width, depth, axis and drive.</summary>
        public CutFrame Cut => _cuts;

        /// <summary>The mean wind at the reference height in the step's frame, world m/s.</summary>
        public Double3 Mean => _level ? _mean : _still ? default : _steady;

        /// <summary>The field's drift since the flight's start in the step's frame, world m.</summary>
        public Double3 Drift => _drift;

        /// <summary>The mean wind's speed at the reference height at second i of the flight's history, m/s: a storm's slow
        /// speed, else the flight's drawn strength.</summary>
        public double StrengthAt(int second) => Storm != null ? Storm.SpeedAt(second) : MeanSpeed;

        /// <summary>The fluctuations' gain at time t (s from the flight's start): a storm's slow speed over the drawn strength,
        /// linear between seconds as Begin's; 1 without a storm. For a reader off the flight thread (the drawn plants).</summary>
        public double GainAt(double t)
        {
            if (_gainAt == null) return 1;
            int last = _gainAt.Length - 1;
            if (!(t > 0)) return _gainAt[0];
            if (t >= last) return _gainAt[last];
            int i = (int)t;
            return _gainAt[i] + (_gainAt[i + 1] - _gainAt[i]) * (t - i);
        }

        /// <summary>
        /// The wind's velocity at a world point in the step's frame, world m/s, over the step's own ground (Begin's): every
        /// point in the step's cut frame when the origin is in one. For a point over that ground only (a plane's tests and
        /// benches); a flight's points each take their own, At(point, ground).
        /// </summary>
        public Double3 At(in Double3 point) => Wind(point, _ground, true);

        /// <summary>
        /// The wind's velocity at a world point in the step's frame, world m/s, its profile over the ground under that point
        /// (m: SampleGround's height, or the soil's over a hole, FlightWorld.SoilUnder; −∞ for none, sheltered). Each rotor, the
        /// body, the coil, a fiber node and a loose piece takes its own, never the drone's for a point elsewhere
        /// (w7-farmland-wind 1.1). A point in the step's cut opening (CutFrame.Holds: within its reach, its ground below the lip)
        /// takes the cut's frame. NaN: a drone's point over a hole, whose soil it does not read: the step's ground and frame, as
        /// At(point) (model 20's and design 10's rule for the drone, whose points lie within 0.4 m of its origin).
        /// </summary>
        public Double3 At(in Double3 point, double ground) => double.IsNaN(ground) ? Wind(point, _ground, true) : Wind(point, ground, false);

        Double3 Wind(in Double3 point, double ground, bool framed)
        {
            Double3 wind = _level ? Air(point, ground, framed) : _still ? default : _steady;
            if (_front != null) wind = wind + _front.At(_front.Uniform ? _origin : point, _t);
            return wind;
        }

        /// <summary>The turbulence alone at a world point in the step's frame, untapered, world m/s: at the scales of its
        /// height over the step's ground (Begin's; the floor's within the cover or with no ground under it).</summary>
        public Double3 Turbulence(in Double3 point)
        {
            if (_scaled)
            {
                double h = point.Y - _ground;
                return Scaled(point, h - _d > _z0 && h < double.PositiveInfinity ? Log(h) : 0);
            }
            double x = 0, y = 0, z = 0;
            for (int m = 0; m < _wave.Length; m++)
            {
                Double3 k = _wave[m];
                double cos = DetMath.Cos(k.X * point.X + k.Y * point.Y + k.Z * point.Z + _offset[m]);
                Double3 a = _amp[m];
                x += a.X * cos;
                y += a.Y * cos;
                z += a.Z * cos;
            }
            return new Double3(x, y, z);
        }

        // The open modes at a point whose profile's log over its ground is λ, ln((min(h, top) − d)/z0): at its own scales, or
        // the one-scale field's (Turbulence).
        Double3 Modes(in Double3 point, double lambda) => _scaled ? Scaled(point, lambda) : Turbulence(point);

        // The height-scaled modes (design 16): each mode's unit band amplitude read off the table at the point's grid offset
        // for the horizontal and the vertical scale, linear between rows, times its polarization and σ.
        Double3 Scaled(in Double3 point, double lambda)
        {
            double sh = DetMath.Min(DetMath.Max(lambda * _perStep + _hA, _hB), _sTop);
            double sw = DetMath.Min(DetMath.Max(lambda * _perStep + _wA, _wB), _sTop);
            if (_cascade != null) return Cascaded(point, sh, sw);
            int jh = (int)sh, jw = (int)sw;
            double th = sh - jh, tw = sw - jw, x = 0, y = 0, z = 0;
            Double3[] wave = _wave, pol = _pol;
            double[] unit = _unit, rise = _rise, offset = _offset;
            for (int m = 0; m < wave.Length; m++)
            {
                Double3 k = wave[m];
                double cos = DetMath.Cos(k.X * point.X + k.Y * point.Y + k.Z * point.Z + offset[m]);
                int ih = m + jh, iw = m + jw;
                double hc = (unit[ih] + th * rise[ih]) * cos, wc = (unit[iw] + tw * rise[iw]) * cos;
                Double3 c = pol[m];
                x += c.X * hc;
                y += c.Y * wc;
                z += c.Z * hc;
            }
            return new Double3(x, y, z);
        }

        // The height-scaled modes with the cascade (w27-gusts design 2, WindCascade): each mode's horizontal part times its node's
        // multiplier from the horizontal scale's root, its vertical part from the vertical's, at the step's drift.
        Double3 Cascaded(in Double3 point, double sh, double sw)
        {
            int nodes = _cascade.Steps + 1;
            Span<double> eh = stackalloc double[nodes];
            Span<double> ew = stackalloc double[nodes];
            _cascade.Nodes(point, sh, sw, true, default, eh, ew);
            int jh = (int)sh, jw = (int)sw;
            double th = sh - jh, tw = sw - jw, x = 0, y = 0, z = 0;
            Double3[] wave = _wave, pol = _pol;
            double[] unit = _unit, rise = _rise, offset = _offset;
            int[] node = _cascade.Node;
            for (int m = 0; m < wave.Length; m++)
            {
                Double3 k = wave[m];
                double cos = DetMath.Cos(k.X * point.X + k.Y * point.Y + k.Z * point.Z + offset[m]);
                int ih = m + jh, iw = m + jw, n = node[m];
                double hc = (unit[ih] + th * rise[ih]) * eh[n] * cos, wc = (unit[iw] + tw * rise[iw]) * ew[n] * cos;
                Double3 c = pol[m];
                x += c.X * hc;
                y += c.Y * wc;
                z += c.Z * hc;
            }
            return new Double3(x, y, z);
        }

        /// <summary>The field's open-mode cascade (w27-gusts design 2), or null for the Gaussian field.</summary>
        public WindCascade Cascade => _cascade;

        /// <summary>The terrain's hills and steps the field carries, or null over a plane.</summary>
        public HillFlow Hills => _hills;

        /// <summary>The first strip's canopy layer, or null without a canopy strip.</summary>
        public CanopyFlow Canopy => _canopies?[0];

        /// <summary>Every strip's canopy layer in the setup's order, or null without one.</summary>
        public CanopyFlow[] Canopies => _canopies;

        // The open field's mean at a height over the ground, over the reference height's.
        double Profile(double h) => Log(h) / _logRef;

        // The profile's log at a height over the ground, ln((min(h, top) − d)/z0): the hills' level too.
        double Log(double h) => DetMath.Log((DetMath.Min(h, _top) - _d) / _z0);

        // A point's air over its ground: in the step's cut opening (framed: every point, At(point)) the cut's, in a step's lee
        // its separated flow, elsewhere the open field.
        Double3 Air(in Double3 point, double ground, bool framed)
        {
            if (_cuts != null && _cuts.Active && (framed || _cuts.Holds(point.X, point.Z, ground)))
            {
                if (point.Y < _cuts.Lip) return InCut(point);
                ground = _cuts.Lip;
            }
            if (_hills != null && _hills.Steps > 0 && _hills.Lee(point.X, point.Z, _mean, out LeeFrame lee)) return InLee(point, ground, lee);
            return Open(point, ground, true, out _);
        }

        // The open field at a point over its ground (the profile, the canopy's and the wakes' shares, the hills), and its
        // mean; with fluctuations false the mean alone.
        Double3 Open(in Double3 point, double ground, bool fluctuations, out Double3 mean)
        {
            mean = default;
            double h = point.Y - ground;
            if (!(h - _d > _z0) || !(h < double.PositiveInfinity)) return default; // in the cover, or with no ground under it
            double lambda = Log(h), profile = lambda / _logRef;
            // The fluctuations' factor: the taper over the ground times the step's gain (a storm's; exactly 1 without one).
            double taper = _gain * DetMath.Min(1, (h - _d) / Preset.TaperHeight);
            if (_canopies != null)
            {
                // The strip whose layer holds the point (CanopyFlow; a map's strips never overlap): its mean blended in by
                // the plan weight, the open modes falling with its σ inside, its eddies carrying the rest.
                CanopyFlow c = null;
                double w = 0;
                foreach (CanopyFlow strip in _canopies)
                {
                    if (!(h < strip.BlendingHeight)) continue;
                    double ws = strip.Weight(point);
                    if (ws > w) { w = ws; c = strip; }
                }
                if (w > 0)
                {
                    double r = c.Decay(h);
                    if (_wakes == null)
                    {
                        double speed = profile + w * (c.Speed(h) / MeanSpeed - profile);
                        mean = Hill(_mean * speed, point.X, point.Z, lambda);
                        if (!fluctuations) return mean;
                        Double3 open = Modes(point, lambda) * (taper * (1 - w * (1 - r)));
                        Double3 canopy = c.Eddies(point) * (taper * r * DetMath.Sqrt(w * c.Layer(h)));
                        return mean + open + canopy;
                    }
                    // With wakes (MapWind's rule): the canopy takes w of the mean and the wake grid the rest, and the wake
                    // eddies √(1 − w) of their excess, so the belt is counted once.
                    _wakes.Sample(point.X, point.Z, h, out WakeSample b);
                    mean = Hill(_mean * ((1 - w) * profile * b.Speed + w * (c.Speed(h) / MeanSpeed)), point.X, point.Z, lambda);
                    if (!fluctuations) return mean;
                    Double3 mixed = mean + Modes(point, lambda) * (taper * (1 - w * (1 - r))) + c.Eddies(point) * (taper * r * DetMath.Sqrt(w * c.Layer(h)));
                    double b2 = b.Turbulence * b.Turbulence - 1;
                    if (!(b2 > 0) || !(b.ObstacleHeight > 0)) return mixed;
                    return mixed + WakeEddies(point, 1 / b.ObstacleHeight) * (DetMath.Sqrt(b2) * SigmaH * (taper * DetMath.Sqrt(1 - w)));
                }
            }
            if (_wakes == null)
            {
                mean = Hill(_mean * profile, point.X, point.Z, lambda);
                return fluctuations ? mean + Modes(point, lambda) * taper : mean;
            }
            _wakes.Sample(point.X, point.Z, h, out WakeSample s);
            mean = Hill(_mean * (profile * s.Speed), point.X, point.Z, lambda);
            if (!fluctuations) return mean;
            Double3 wind = mean + Modes(point, lambda) * taper;
            double t2 = s.Turbulence * s.Turbulence - 1;
            if (!(t2 > 0) || !(s.ObstacleHeight > 0)) return wind;
            return wind + WakeEddies(point, 1 / s.ObstacleHeight) * (DetMath.Sqrt(t2) * SigmaH * taper);
        }

        // The hills' perturbation of an undisturbed horizontal mean u at plan (x, z) and the profile's log λ (HillFlow):
        // u + S·u along the ground, G·u upward; u itself over a plane and off the hills' grid.
        Double3 Hill(in Double3 u, double x, double z, double lambda)
        {
            if (_hills == null || !_hills.Sample(x, z, lambda, out HillSample s)) return u;
            return new Double3(u.X + (s.S11 * u.X + s.S12 * u.Z), s.G1 * u.X + s.G2 * u.Z, u.Z + (s.S12 * u.X + s.S22 * u.Z));
        }

        /// <summary>
        /// The separated lee of a terrain step (w7-farmland-wind 1.1, design 4; HillFlow.Lee): a backward-facing step of
        /// depth D, the lip's height less the point's own ground, read as Cavity's closed bubble behind a step.
        /// - **The bubble** to X_R = 7.2·D (Cavity.StepReattachment: Hotta et al. 1998's step, the literature's 7.0–7.5):
        ///   below the lip, Roshko's cell over the bubble, u = A·cos(πη/D)·sin(πξ/X_R) across the step and
        ///   w = A·(D/X_R)·cos(πξ/X_R)·sin(πη/D), A = c_v·U, U the field's own mean across the step at h_o = 1.5·D over the
        ///   lip (Cavity's drive); the component along the step is the open field's over the floor (the independence
        ///   principle: a swept separation takes the normal component); the fluctuation the floor's own (Cavity's closed
        ///   regime: τ = 1). Above the lip, the field over the lip.
        /// - **The recovery** over Cavity.RecoveryLengths bubble lengths (assumed, as Cavity's): the separated field's share
        ///   falls linearly from 1 at X_R to 0, the open field over the floor taking the rest, its cell held at X_R's.
        /// - Within the floor's cover (d + z0) the air is still, as on any ground; a step under it separates nothing.
        /// </summary>
        Double3 InLee(in Double3 point, double ground, in LeeFrame lee)
        {
            Double3 floor = Open(point, ground, true, out Double3 floorMean);
            double depth = lee.Lip - ground;
            if (!(depth - _d > _z0) || !(point.Y - ground - _d > _z0)) return floor;
            double xr = Cavity.StepReattachment * depth, share = lee.Xi <= xr ? 1 : 1 - (lee.Xi - xr) / (Cavity.RecoveryLengths * xr);
            if (!(share > 0)) return floor;
            if (!(point.Y < lee.Lip)) return Open(point, lee.Lip, true, out _) * share + floor * (1 - share);
            Open(new Double3(point.X, lee.Lip + Cavity.DriveHeightOverDepth * depth, point.Z), lee.Lip, false, out Double3 drive);
            double u0 = drive.X * lee.NX + drive.Z * lee.NZ;
            if (!(u0 > 0)) return floor;
            double eta = lee.Lip - point.Y, a = Cavity.CellStrength * u0;
            DetMath.SinCos(Pi * eta / depth, out double se, out double ce);
            DetMath.SinCos(Pi * DetMath.Min(lee.Xi, xr) / xr, out double sx, out double cx);
            double u = a * ce * sx, w = a * depth / xr * cx * se;
            double along = floorMean.X * lee.NX + floorMean.Z * lee.NZ;
            var bubble = new Double3(floorMean.X + (u - along) * lee.NX, w, floorMean.Z + (u - along) * lee.NZ);
            return floor + (bubble - floorMean) * share;
        }

        // Below a cut's lip (design 10): the cavity's mean, and the field's fluctuation at the point with its shares at the
        // drive's height, times τ·Λ (CutFrame.Flow); still in the walls, under a roof or without a drive.
        Double3 InCut(in Double3 point)
        {
            Double3 mean = _cuts.Flow(point, out double scale);
            if (!(scale > 0)) return mean;
            Double3 fluctuation = Modes(point, _cutLambda) * _cutOpen;
            if (_cutStrip != null) fluctuation = fluctuation + _cutStrip.Eddies(point) * _cutCanopy;
            if (_cutWake > 0) fluctuation = fluctuation + WakeEddies(point, _cutWakeInv) * _cutWake;
            return mean + fluctuation * scale;
        }

        // The wake eddies' sum at a point for an obstacle of height 1/inv, each component of unit σ.
        Double3 WakeEddies(in Double3 point, double inv)
        {
            Double3 eddies = default;
            for (int m = 0; m < _eddyDir.Length; m++)
            {
                Double3 k = _eddyDir[m];
                double along = k.X * point.X + k.Y * point.Y + k.Z * point.Z + _eddyOffset[m];
                double cos = DetMath.Cos(along * _eddyScale[m] * inv + _eddyPhase[m]);
                eddies = eddies + _eddyAmp[m] * cos;
            }
            return eddies;
        }

        /// <summary>The wind's velocity of a speed blowing from a bearing, world (+X east, +Z north), m/s.</summary>
        public static Double3 Toward(double fromDeg, double speed)
        {
            DetMath.SinCos(fromDeg * DegToRad, out double sin, out double cos);
            return new Double3(-sin * speed, 0, -cos * speed);
        }

        /// <summary>
        /// The von Kármán spectrum's energy between ka and kb for σ and L, m²/s²: Simpson's rule on 8 intervals of
        /// E(k) = 1.5·σ²·(k/k_e)⁴ / (k_e·½B(5/2, 1/3)·(1 + (k/k_e)²)^(17/6)), the power as q²·√q·∛q.
        /// </summary>
        public static double BandEnergy(double ka, double kb, double sigma, double scale)
        {
            double ke = 1 / (Knee * scale), c = 1.5 * sigma * sigma / (ke * SpectrumIntegral), h = (kb - ka) / 8, sum = 0;
            for (int i = 0; i <= 8; i++)
            {
                double x = (ka + h * i) / ke, q = 1 + x * x;
                double e = c * x * x * x * x / (q * q * DetMath.Sqrt(q) * DetMath.Cbrt(q));
                sum += e * (i == 0 || i == 8 ? 1 : i % 2 == 1 ? 4 : 2);
            }
            return sum * h / 3;
        }

        // A unit vector across `along` (a unit vector) at the angle 2π·u about it.
        internal static Double3 Across(in Double3 along, double u)
        {
            Double3 e1 = Double3.Cross(along, DetMath.Abs(along.Y) < 0.9 ? new Double3(0, 1, 0) : new Double3(1, 0, 0));
            e1 = e1 * (1 / e1.Length());
            Double3 e2 = Double3.Cross(along, e1);
            DetMath.SinCos(TwoPi * u, out double sin, out double cos);
            return e1 * cos + e2 * sin;
        }

        // Draw i of a counter-based stream as a uniform value in [0, 1): the top 53 bits, exactly.
        internal static double Unit(in SeedStream stream, ulong i) => (stream.BitsAt(i) >> 11) * (1.0 / 9007199254740992.0);

        // Draw i of a stream as a nearly normal value (Irwin–Hall: 12 uniforms less 6, bounded by ±6).
        static double Normal(in SeedStream stream, ulong i)
        {
            double sum = -6;
            for (ulong j = 0; j < 12; j++) sum += Unit(stream, 12 * i + j);
            return sum;
        }

        // ceil(x) for |x| < 2^53, from the basic operations.
        static double Ceiling(double x)
        {
            double t = (long)x;
            return t < x ? t + 1 : t;
        }

        /// <summary>
        /// The direction's deviation from the prevailing bearing, degrees, at each second from `start` to start + Horizon:
        /// wind_history_fixture.py's meander and shifts on this flight's streams. The meander: x ← a1·x + b1·w and
        /// y ← a2·y + (1 − a2)·x (y from the old x) from rest 10 time constants before second 0, a1 = e^(−1/τ),
        /// a2 = e^(−1/lag), b1 = √(1 − a1²), w wind.meander's draw per second, then σ·y over the pair's stationary
        /// spread. The shifts: onsets from 10 time constants before second 0 by exponential gaps, each a ramp then a
        /// return summed by one recurrence (the fixture's own).
        /// </summary>
        static double[] Deviation(FlightRandom random, in WindPreset p, int start)
        {
            int n = start + p.Horizon + 1;
            var dev = new double[n];
            int burn = (int)(10 * p.MeanderTau);
            double a1 = DetMath.Exp(-1 / p.MeanderTau), a2 = DetMath.Exp(-1 / p.MeanderLag);
            double gain = DetMath.Sqrt((1 - a2) * (1 - a2) * (1 + a1 * a2) / ((1 - a2 * a2) * (1 - a1 * a2)));
            double b1 = DetMath.Sqrt(1 - a1 * a1), x = 0, y = 0;
            SeedStream meander = random.Open("wind.meander");
            for (int i = 0; i < burn + n; i++)
            {
                y = a2 * y + (1 - a2) * x;
                x = a1 * x + b1 * Normal(meander, (ulong)i);
                if (i >= burn) dev[i - burn] = p.MeanderSigmaDeg * y / gain;
            }

            SeedStream shift = random.Open("wind.shift");
            var enter = new double[n];
            double end = n - 1, onset = -10 * p.MeanderTau;
            for (ulong s = 0; ; s++)
            {
                onset += -DetMath.Log(1 - Unit(shift, 4 * s)) / p.ShiftRate;
                if (onset >= end) break;
                double amp = p.ShiftLoDeg + (p.ShiftHiDeg - p.ShiftLoDeg) * Unit(shift, 4 * s + 1);
                if (Unit(shift, 4 * s + 2) < 0.5) amp = -amp;
                double ramp = p.RampLo + (p.RampHi - p.RampLo) * Unit(shift, 4 * s + 3);
                int i = (int)DetMath.Max(0, Ceiling(onset));
                while (i < n && i - onset < ramp)
                {
                    dev[i] += amp * (i - onset) / ramp;
                    i++;
                }
                if (i < n) enter[i] += amp * DetMath.Exp(-(i - onset - ramp) / p.MeanderTau);
            }
            double q = DetMath.Exp(-1 / p.MeanderTau), d = 0;
            for (int i = 0; i < n; i++)
            {
                d = d * q + enter[i];
                dev[i] += d;
            }
            var fromStart = new double[p.Horizon + 1];
            Array.Copy(dev, start, fromStart, 0, fromStart.Length);
            return fromStart;
        }
    }
}
