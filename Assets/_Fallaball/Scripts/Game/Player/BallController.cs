using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// The player's ball: moves in constant world-space steps (fall + smoothed horizontal steering), owns its visuals.
    /// Movement is advanced by RunController in fixed sub-steps so behaviour is identical at 30, 60 and 120 FPS.
    /// </summary>
    public sealed class BallController : MonoBehaviour
    {
        private MovementTuning _m;
        private MaterialLibrary _mats;
        private Transform _visual, _bubble;
        private MeshRenderer _ballRenderer, _bubbleRenderer;
        private TrailRenderer _trail, _flame, _twinA, _twinB;
        private TrailStyle _style;
        private bool _faceFront;
        private BallDefinition _def; private Material _ballMat; private Transform _acc; private float _pulseT;
        private float _styleTime;
        private float _vx, _spin, _roll, _pulse, _bubblePulse;
        private bool _shield;

        public Vector2 Position { get; private set; }
        public float HitRadius => _m.ballRadius * _m.hitboxForgiveness;
        public float VisualRadius => _m.ballRadius;
        public float LateralVelocity => _vx;

        public void Build(MovementTuning movement, MaterialLibrary mats)
        {
            _m = movement; _mats = mats;

            var vis = new GameObject("Visual");
            vis.transform.SetParent(transform, false);
            vis.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere;
            _ballRenderer = vis.AddComponent<MeshRenderer>();
            _ballRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _visual = vis.transform;
            _visual.localScale = Vector3.one * (_m.ballRadius * 2f);

            var bub = new GameObject("ShieldBubble");
            bub.transform.SetParent(transform, false);
            bub.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere;
            _bubbleRenderer = bub.AddComponent<MeshRenderer>();
            _bubbleRenderer.sharedMaterial = mats.Bubble;
            _bubble = bub.transform;
            bub.SetActive(false);

            _trail = NewTrail("Trail", mats.FlatAlpha, 0.3f, _m.ballRadius * 1.1f);
            _flame = NewTrail("Flame", mats.FlatAdd, 0.45f, _m.ballRadius * 1.5f);
            _flame.emitting = false;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.15f), 0.4f), new GradientColorKey(new Color(0.6f, 0.2f, 0.9f), 1f) },
                      new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(0f, 1f) });
            _flame.colorGradient = g;
            _twinA = NewTrail("TwinA", mats.FlatAdd, 0.45f, _m.ballRadius * 0.45f); _twinB = NewTrail("TwinB", mats.FlatAdd, 0.45f, _m.ballRadius * 0.45f);
            _twinA.emitting = _twinB.emitting = false;
        }

        private static AnimationCurve Curve(params (float t, float w)[] k)
        {
            var kf = new Keyframe[k.Length]; for (int i = 0; i < k.Length; i++) kf[i] = new Keyframe(k[i].t, k[i].w);
            var c = new AnimationCurve(kf); for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0.3f); return c;
        }

        private TrailRenderer NewTrail(string name, Material mat, float time, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 0, 0.05f);
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = mat; t.time = time; t.minVertexDistance = 0.08f;
            t.alignment = LineAlignment.TransformZ;
            t.widthCurve = new AnimationCurve(new Keyframe(0, width), new Keyframe(1, 0));
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        public void SetSkin(BallDefinition def)
        {
            _ballRenderer.sharedMaterial = _mats.Ball(def);
            var c = def.trailColor; var a = def.accentColor.maxColorComponent > 0.9f && def.accentColor.r + def.accentColor.g + def.accentColor.b > 2.7f ? c : def.accentColor;
            var g = new Gradient();
            if (def.effect == BallEffect.Rainbow)
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, .4f, .5f), 0f), new GradientColorKey(new Color(1f, .9f, .4f), .25f), new GradientColorKey(new Color(.4f, 1f, .7f), .5f), new GradientColorKey(new Color(.4f, .7f, 1f), .75f), new GradientColorKey(new Color(.8f, .5f, 1f), 1f) },
                          new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            else
                g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(Color.Lerp(c, a, 0.7f), 1f) },
                          new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = g;
            ApplyTrailStyle(def, c, a, g);
            _def = def; _ballMat = _ballRenderer.sharedMaterial;
            BuildAccessory(def);
            // Overdrive flame takes the skin's colours so each premium ball "overdrives" differently
            var fg = new Gradient();
            fg.SetKeys(new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.7f), 0f), new GradientColorKey(c, 0.4f), new GradientColorKey(a.maxColorComponent < 0.2f ? c : a, 1f) },
                       new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            if (def.rarity >= Rarity.Epic || def.effect == BallEffect.Flame) _flame.colorGradient = fg;
        }

        /// <summary>Optional 3D parts: a tilted ring/disc (Saturn, Black Hole) or wing stubs (Starship). Depth-tested, so the ring passes behind and in front of the ball.</summary>
        private void BuildAccessory(BallDefinition def)
        {
            if (_acc != null) { Destroy(_acc.gameObject); _acc = null; }
            _acc = BuildAccessoryFor(transform, def, _mats, _m.ballRadius * 2f);
        }

        /// <summary>Shared by the gameplay ball and the store's 3D preview.</summary>
        public static Transform BuildAccessoryFor(Transform parent, BallDefinition def, MaterialLibrary mats, float d)
        {
            if (def.accessory == BallAccessory.None) return null;
            var go = new GameObject("Accessory"); go.transform.SetParent(parent, false);
            if (def.accessory == BallAccessory.Ring || def.accessory == BallAccessory.Disc)
            {
                bool disc = def.accessory == BallAccessory.Disc;
                var q = new GameObject("RingQuad"); q.transform.SetParent(go.transform, false);
                q.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad;
                var mr = q.AddComponent<MeshRenderer>(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mat = new Material(disc ? mats.RingDiscHole : mats.RingDiscSaturn); mat.SetColor("_Color", disc ? def.accentColor * 1.4f : Color.Lerp(def.accentColor, Color.white, 0.2f));
                mr.sharedMaterial = mat;
                q.transform.localScale = Vector3.one * d * (disc ? 2.7f : 3.0f);
                q.transform.localRotation = Quaternion.Euler(disc ? 72f : 66f, 0f, disc ? 0f : -18f);
            }
            else if (def.accessory == BallAccessory.Fins)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var f = new GameObject("Fin"); f.transform.SetParent(go.transform, false);
                    f.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere;
                    var mr = f.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats.Lit(def.accentColor, 0.3f, 0.55f); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    f.transform.localPosition = new Vector3(s * d * 0.5f, -d * 0.18f, 0.02f);
                    f.transform.localScale = new Vector3(d * 0.5f, d * 0.12f, d * 0.3f);
                    f.transform.localRotation = Quaternion.Euler(0, 0, s * -28f);
                }
            }
            return go.transform;
        }

        /// <summary>Different silhouettes and materials per skin: soft ribbon, glow, tapered comet, twin helix, sine wave, long beam.</summary>
        private void ApplyTrailStyle(BallDefinition def, Color c, Color a, Gradient g)
        {
            _style = def.trailStyle; float r = _m.ballRadius;
            // character skins keep their face towards the camera (gentle sway instead of a full spin)
            switch (def.pattern) { case BallPattern.Chick: case BallPattern.Owl: case BallPattern.Penguin: case BallPattern.Ladybug: case BallPattern.Rocket: case BallPattern.Panda: case BallPattern.Visor: case BallPattern.Orange: case BallPattern.Peppermint: case BallPattern.Starship: case BallPattern.YinYang: case BallPattern.Cyber: case BallPattern.Royale: case BallPattern.Phoenix: case BallPattern.Phantom: _faceFront = true; break; default: _faceFront = false; break; }
            bool add = _style != TrailStyle.Ribbon;
            _trail.sharedMaterial = add ? _mats.FlatAdd : _mats.FlatAlpha;
            _twinA.emitting = _twinB.emitting = false; _twinA.Clear(); _twinB.Clear();
            _trail.transform.localPosition = new Vector3(0, 0, 0.05f);
            var hot = new Gradient();
            hot.SetKeys(new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.55f), 0f), new GradientColorKey(c, 0.35f), new GradientColorKey(a, 1f) },
                        new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.45f, 0.4f), new GradientAlphaKey(0f, 1f) });
            switch (_style)
            {
                case TrailStyle.Glow:
                    _trail.time = 0.5f; _trail.widthCurve = Curve((0f, r * 2.1f), (0.5f, r * 1.3f), (1f, 0f)); _trail.colorGradient = hot; break;
                case TrailStyle.Comet:
                    _trail.time = 0.75f; _trail.widthCurve = Curve((0f, r * 1.9f), (0.2f, r * 1.2f), (1f, 0f)); _trail.colorGradient = hot; break;
                case TrailStyle.Beam:
                    _trail.time = 0.9f; _trail.widthCurve = Curve((0f, r * 0.7f), (0.7f, r * 0.45f), (1f, 0f)); _trail.colorGradient = hot; break;
                case TrailStyle.Twin:
                    _trail.time = 0.4f; _trail.widthCurve = Curve((0f, r * 0.8f), (1f, 0f)); _trail.colorGradient = hot;
                    foreach (var t in new[] { _twinA, _twinB })
                    {
                        t.time = 0.55f; t.widthCurve = Curve((0f, r * 0.5f), (1f, 0f)); t.emitting = true;
                        if (def.trailColor2.a > 0f)
                        {
                            var cc = t == _twinA ? def.trailColor : def.trailColor2; var gg = new Gradient();
                            gg.SetKeys(new[] { new GradientColorKey(cc, 0f), new GradientColorKey(cc, 1f) }, new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
                            t.colorGradient = gg;
                        }
                        else t.colorGradient = hot;
                    }
                    break;
                case TrailStyle.Wave:
                    _trail.time = 0.65f; _trail.widthCurve = Curve((0f, r * 1.1f), (1f, 0f)); _trail.colorGradient = hot; break;
                default:
                    _trail.time = 0.3f; _trail.widthCurve = Curve((0f, r * 1.1f), (1f, 0f)); break;
            }
        }

        public void ResetTo(Vector2 position)
        {
            Position = position; _vx = 0f; _pulse = 0f; _roll = 0f;
            transform.position = new Vector3(position.x, position.y, 0f);
            _trail.Clear(); _flame.Clear();
            SetVisible(true); SetShield(false); SetOverdrive(false);
        }

        /// <summary>Advances one fixed step and returns the previous position (for swept collision).</summary>
        public Vector2 Step(float dt, float targetX, float fallSpeed)
        {
            Vector2 prev = Position;
            float limit = _m.fieldHalfWidth - _m.ballRadius;
            float x = Mathf.SmoothDamp(Position.x, Mathf.Clamp(targetX, -limit, limit), ref _vx, _m.steerSmoothTime, _m.maxLateralSpeed, dt);
            if (Mathf.Abs(x) >= limit) { x = Mathf.Clamp(x, -limit, limit); _vx = 0f; } // soft wall: slide, never die
            Position = new Vector2(x, Position.y - fallSpeed * dt);
            _roll -= _vx * dt * 35f;
            _spin += (30f + fallSpeed * 4f) * dt;
            return prev;
        }

        public void ShiftWorld(float deltaY)
        {
            Position += new Vector2(0f, deltaY);
            transform.position = new Vector3(Position.x, Position.y, 0f);
            _trail.Clear(); _flame.Clear();
        }

        public void SetVisible(bool visible) { _visual.gameObject.SetActive(visible); _trail.emitting = visible; }
        public void SetShield(bool on) { _shield = on; _bubble.gameObject.SetActive(on); }
        public void SetOverdrive(bool on, float strength = 1f)
        {
            _flame.emitting = on;
            _flame.widthMultiplier = Mathf.Max(0.01f, strength);
        }

        private void AnimateTrails(float dt)
        {
            _styleTime += dt;
            float r = _m.ballRadius;
            if (_style == TrailStyle.Twin)
            {
                float s = Mathf.Sin(_styleTime * 11f) * r * 0.9f;
                _twinA.transform.localPosition = new Vector3(s, 0, 0.05f); _twinB.transform.localPosition = new Vector3(-s, 0, 0.05f);
            }
            else if (_style == TrailStyle.Wave) _trail.transform.localPosition = new Vector3(Mathf.Sin(_styleTime * 9f) * r * 0.7f, 0, 0.05f);
        }

        public void Pulse(float amount = 0.25f) { _pulse = amount; }

        private void LateUpdate()
        {
            transform.position = new Vector3(Position.x, Position.y, 0f);
            _visual.localRotation = Quaternion.Euler(0f, _faceFront ? Mathf.Sin(_spin * 0.05f) * 24f : _spin, _roll);
            AnimateTrails(Time.deltaTime);
            if (_def != null)
            {
                _pulseT += Time.deltaTime;
                if (_def.pulseSpeed > 0f && _ballMat != null) _ballMat.SetColor("_EmissionColor", _def.glow * (0.55f + 0.45f * Mathf.Sin(_pulseT * _def.pulseSpeed)));
                if (_acc != null && _def.accessory != BallAccessory.Fins) _acc.localRotation = Quaternion.Euler(Mathf.Sin(_pulseT * 1.7f) * 6f, 0f, Mathf.Sin(_pulseT * 1.1f) * 5f);
            }
            _pulse = Mathf.MoveTowards(_pulse, 0f, Time.unscaledDeltaTime * 1.6f);
            float s = _m.ballRadius * 2f * (1f + _pulse * Mathf.Sin(_pulse * 18f));
            _visual.localScale = new Vector3(s, s, s);
            if (_shield)
            {
                _bubblePulse += Time.unscaledDeltaTime * 4f;
                float b = _m.ballRadius * 2f * (1.55f + 0.05f * Mathf.Sin(_bubblePulse));
                _bubble.localScale = new Vector3(b, b, b);
            }
        }
    }
}
