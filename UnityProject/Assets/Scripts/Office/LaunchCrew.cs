using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SysVector3 = System.Numerics.Vector3;

namespace SaaSGame.Office
{
    /// <summary>
    /// Brings the founder and everyone at work together for a launch. Only the bodies move:
    /// the employees' own records, and so the day's work, stay as they were.
    /// </summary>
    public sealed class LaunchCrew
    {
        private const float Pace = 1.9f;

        private sealed class Walker
        {
            public int Kind; // -1 is the founder
            public Transform Body;
            public readonly List<Vector3> Path = new List<Vector3>();
            public string Clip = "";
        }

        private readonly List<Walker> _walkers = new List<Walker>();
        private OfficeCrew _crew;
        private Animator _founder;
        private float _facing;

        public Vector3 Centre { get; private set; }
        public int TeamSize => _walkers.Count(w => w.Kind >= 0);
        public bool Settled => _walkers.All(w => w.Path.Count == 0);

        private static SysVector3 Sys(Vector3 v) => new SysVector3(v.x, v.y, v.z);
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <param name="yaw">Degrees the group turns to, so the faces meet the camera.</param>
        public void Gather(OfficeCrew crew, GameObject founder, Animator founderAnimator, Dictionary<string, object> plan, float yaw)
        {
            Dismiss();
            _crew = crew;
            _founder = founderAnimator;
            _facing = yaw;
            var here = Flat(founder.transform.position);
            var team = new List<int>();
            if (crew != null && crew.gameObject.activeInHierarchy)
                for (var i = 0; i < crew.Records.Count && i < crew.People.Count; i++)
                    if (crew.People[i].activeInHierarchy && crew.Actors[i] != null && crew.Records[i].GetString("mode", "away") != "away") team.Add(i);

            var (centre, spots) = Place(plan, here, team.Count);
            Centre = centre;
            var lead = new Walker { Kind = -1, Body = founder.transform };
            Route(plan, lead, here, centre);
            _walkers.Add(lead);
            foreach (var kind in team.OrderBy(i => Vector3.Distance(Flat(crew.People[i].transform.localPosition), centre)))
            {
                if (spots.Count == 0) break; // no room left: they follow the launch from their desk
                var from = Flat(crew.People[kind].transform.localPosition);
                var spot = spots.OrderBy(p => Vector3.Distance(p, from)).First();
                var walker = new Walker { Kind = kind, Body = crew.People[kind].transform };
                if (!Route(plan, walker, from, spot)) continue;
                spots.Remove(spot);
                crew.Staged.Add(kind);
                if (crew.Cups[kind] != null) crew.Cups[kind].SetActive(false);
                _walkers.Add(walker);
            }
        }

        /// <summary>The nearest place with enough free floor for everyone: two at each side, the rest behind.</summary>
        private (Vector3, List<Vector3>) Place(Dictionary<string, object> plan, Vector3 from, int people)
        {
            var turn = Quaternion.Euler(0f, _facing, 0f);
            var offsets = new List<Vector3>();
            foreach (var (side, back) in new[] { (0.62f, 0.10f), (-0.62f, 0.10f), (1.22f, 0.26f), (-1.22f, 0.26f), (0.34f, 0.72f), (-0.34f, 0.72f), (0.96f, 0.84f), (-0.96f, 0.84f), (1.60f, 0.90f), (-1.60f, 0.90f) })
                offsets.Add(turn * new Vector3(side, 0f, -back));
            var tries = new List<Vector3> { from };
            for (var x = -5; x <= 5; x++)
                for (var z = -5; z <= 5; z++)
                    if (x != 0 || z != 0) tries.Add(from + new Vector3(x * 0.55f, 0f, z * 0.55f));
            var need = Mathf.Min(people, offsets.Count);
            var best = (from, new List<Vector3>());
            foreach (var centre in tries.OrderBy(p => Vector3.Distance(p, from)))
            {
                if (centre != from && !StudioNavigation.Open(plan, Sys(centre), Sys(centre + Vector3.right * 0.02f))) continue;
                var open = offsets.Select(o => centre + o).Where(p => StudioNavigation.Open(plan, Sys(centre), Sys(p))).ToList();
                if (open.Count <= best.Item2.Count && !(centre == from && need == 0)) continue;
                if (centre != from && StudioNavigation.InteractionPath(plan, Sys(from), Sys(centre)).Count == 0) continue;
                best = (centre, open);
                if (open.Count >= need) break;
            }
            return best;
        }

        private static bool Route(Dictionary<string, object> plan, Walker walker, Vector3 from, Vector3 to)
        {
            walker.Path.Clear();
            if (Vector3.Distance(from, to) < 0.02f) return true;
            foreach (var p in StudioNavigation.InteractionPath(plan, Sys(from), Sys(to))) walker.Path.Add(new Vector3(p.X, 0f, p.Z));
            return walker.Path.Count > 0;
        }

        public void Act(CrewAct act, float seconds)
        {
            if (_crew == null) return;
            foreach (var w in _walkers)
                if (w.Kind >= 0) _crew.Actors[w.Kind]?.Begin(act, seconds);
        }

        public void Tick(float delta)
        {
            foreach (var w in _walkers)
            {
                if (w.Body == null) continue;
                var left = Pace * delta;
                while (w.Path.Count > 0 && left > 0f)
                {
                    var to = w.Path[0];
                    var at = Flat(w.Body.localPosition);
                    var far = Vector3.Distance(at, to);
                    if (far > 0.001f) Turn(w.Body, Quaternion.LookRotation(to - at).eulerAngles.y, delta);
                    w.Body.localPosition = Vector3.MoveTowards(at, to, left);
                    left -= far;
                    if (far <= 0.001f || left >= 0f) w.Path.RemoveAt(0);
                }
                var walking = w.Path.Count > 0;
                if (!walking) Turn(w.Body, _facing, delta);
                Animate(w, walking ? "Walk" : "Idle", delta);
            }
        }

        private static void Turn(Transform body, float yaw, float delta)
            => body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-delta * 9f));

        private void Animate(Walker w, string clip, float delta)
        {
            var anim = w.Kind < 0 ? _founder : _crew.Animators[w.Kind];
            if (anim == null || anim.runtimeAnimatorController == null || !anim.gameObject.activeInHierarchy) return;
            if (w.Clip != clip)
            {
                if (w.Clip == "") anim.Play(clip, 0, 0f);
                else anim.CrossFadeInFixedTime(clip, 0.18f, 0, 0f);
                w.Clip = clip;
            }
            anim.speed = 1f;
            if (w.Kind < 0) return; // the founder's animator runs by itself
            anim.Update(delta * (0.93f + w.Kind % 3 * 0.09f));
            _crew.Actors[w.Kind]?.Pose(new CrewMoment { Walking = clip == "Walk", Standing = clip == "Idle", Mood = CrewMood.Calm }, delta);
        }

        /// <summary>Everyone is back at what they were doing; the founder stays where they stand.</summary>
        public void Dismiss()
        {
            if (_crew != null) _crew.Unstage();
            if (_founder != null && _walkers.Count > 0 && _founder.gameObject.activeInHierarchy) _founder.Play("Idle");
            _walkers.Clear();
            _crew = null;
        }
    }
}
