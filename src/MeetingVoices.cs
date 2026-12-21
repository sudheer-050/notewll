using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Notewll
{
    static class MeetingVoices
    {
        static double Similarity(double[] a, double[] b)
        {
            if (a == null || b == null || a.Length != 256 || b.Length != 256) return -1;
            double dot = 0, aa = 0, bb = 0;
            for (int i = 0; i < a.Length; i++) { dot += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
            return aa == 0 || bb == 0 ? -1 : dot / Math.Sqrt(aa * bb);
        }
        const double SameVoice = 0.72;  // average voice-print similarity that joins two groups of reliable turns
        const double ReliableSeconds = 1.5;  // shorter turns give noisy prints: they join the nearest speaker instead of starting one
        static double Seconds(NoteSegment s) { return s.Frames / 16000.0; }
        // In a meeting that records both sources, the microphone is the user; only the call audio needs separating.
        static bool Separates(NoteDocument note, string source) { return !(source == "Microphone" && note.Mode == "Both"); }
        static double[] Unit(double[] v) { double n = Math.Sqrt(v.Sum(x => x * x)); return n == 0 ? v : v.Select(x => x / n).ToArray(); }
        static double[] Centroid(IEnumerable<NoteSegment> group)
        {
            var sum = new double[256]; foreach (var s in group) { var u = Unit(s.VoiceEmbedding); for (int i = 0; i < 256; i++) sum[i] += u[i]; }
            return sum;
        }
        static bool Generic(string label) { return String.IsNullOrWhiteSpace(label) || label == "Unassigned speaker" || Regex.IsMatch(label, @"^Speaker \d+$"); }
        static bool Printed(NoteSegment s) { return s.VoiceEmbedding != null && s.VoiceEmbedding.Length == 256; }

        // Live labels while recording: each turn joins the speaker whose voice it is closest to.
        public static void Assign(NoteDocument note, NoteSegment turn)
        {
            var names = Introductions.Find(turn.RawText);
            if (!Separates(note, turn.Source))
            {
                turn.VoiceId = ""; turn.SpeakerLabel = "";
                if (names.Count == 1) { turn.Introduction = names[0]; if (!note.NameEdited) note.UserName = names[0]; }
                return;
            }
            if (!Printed(turn)) { turn.VoiceEmbedding = null; turn.VoiceId = ""; turn.SpeakerLabel = "Unassigned speaker"; }
            else
            {
                var best = note.Segments.Where(s => s != turn && s.Source == turn.Source && !String.IsNullOrEmpty(s.VoiceId) && Printed(s)).GroupBy(s => s.VoiceId)
                    .Select(g => new { Id = g.Key, Label = g.Select(s => s.SpeakerLabel).FirstOrDefault(l => !Generic(l)), Score = Similarity(Centroid(g.Where(s => Seconds(s) >= ReliableSeconds).DefaultIfEmpty(g.First())), turn.VoiceEmbedding) })
                    .OrderByDescending(s => s.Score).FirstOrDefault();
                bool joins = best != null && (best.Score >= SameVoice || Seconds(turn) < ReliableSeconds && best.Score >= 0.45);
                turn.VoiceId = joins ? best.Id : "Speaker " + (note.Segments.Where(s => Separates(note, s.Source)).Select(s => s.VoiceId).Where(v => !String.IsNullOrEmpty(v)).Distinct().Count() + 1);
                turn.SpeakerLabel = joins && best.Label != null ? best.Label : "";
            }
            if (names.Count == 1 && !String.IsNullOrEmpty(turn.VoiceId))
            {
                turn.Introduction = names[0]; turn.SpeakerLabel = names[0];
                foreach (var previous in note.Segments.Where(s => s.VoiceId == turn.VoiceId)) previous.SpeakerLabel = names[0];
                if (!note.Participants.Contains(names[0])) note.Participants.Add(names[0]);
            }
        }

        // Without headphones the microphone also hears the call. Those microphone lines repeat what the
        // computer audio already has at the same moment, so they are taken out of the transcript and kept
        // in note.Echoes: other people's words are never attributed to you. Lines where you speak stay yours.
        static string[] Words(string text) { return Regex.Matches((text ?? "").ToLowerInvariant(), @"[\p{L}\p{N}']+").Cast<Match>().Select(m => m.Value).ToArray(); }
        public static int RemoveEchoes(NoteDocument note)
        {
            if (note.Mode != "Both") return 0;
            if (note.Echoes == null) note.Echoes = new List<NoteSegment>();
            var call = note.Segments.Where(s => s.Source == "Computer" && s.Complete && !String.IsNullOrWhiteSpace(s.RawText ?? s.Text)).ToList();
            if (call.Count == 0) return 0;
            const long Slack = 2 * 16000; // recognizer timestamps on the two tracks can differ by a second or two
            var echoes = new List<NoteSegment>();
            foreach (var mine in note.Segments.Where(s => s.Source == "Microphone" && s.Complete && !String.IsNullOrWhiteSpace(s.RawText ?? s.Text)))
            {
                var words = Words(mine.RawText ?? mine.Text); if (words.Length == 0) continue;
                var heard = new HashSet<string>(call.Where(c => c.StartFrame < mine.StartFrame + mine.Frames + Slack && c.StartFrame + c.Frames > mine.StartFrame - Slack).SelectMany(c => Words(c.RawText ?? c.Text)));
                if (heard.Count == 0) continue;
                double repeated = words.Count(heard.Contains) / (double)words.Length;
                if (repeated >= (words.Length <= 2 ? 1.0 : 0.6)) echoes.Add(mine);
            }
            foreach (var echo in echoes) { note.Segments.Remove(echo); note.Echoes.Add(echo); }
            return echoes.Count;
        }

        // After the meeting: regroup every turn using the whole recording, which corrects early guesses.
        // Reliable turns are grouped by average similarity; short turns join the closest group;
        // turns without a voice print take the speaker of the nearest turn when it is within 1.5 seconds.
        public static void Regroup(NoteDocument note)
        {
            foreach (var source in note.Segments.Select(s => s.Source).Distinct().Where(src => Separates(note, src)).ToArray())
            {
                var turns = note.Segments.Where(s => s.Source == source && s.Complete && !String.IsNullOrWhiteSpace(s.RawText)).OrderBy(s => s.StartFrame).ToList();
                var printed = turns.Where(Printed).ToList();
                if (printed.Count == 0) continue;
                var reliable = printed.Where(s => Seconds(s) >= ReliableSeconds).ToList(); if (reliable.Count == 0) reliable = printed.ToList();
                var units = reliable.Select(s => Unit(s.VoiceEmbedding)).ToArray(); int n = units.Length;
                var link = new double[n, n];
                for (int i = 0; i < n; i++) for (int j = i; j < n; j++) { double d = 0; for (int k = 0; k < 256; k++) d += units[i][k] * units[j][k]; link[i, j] = link[j, i] = d; }
                var members = Enumerable.Range(0, n).Select(i => new List<int> { i }).ToArray(); var alive = Enumerable.Range(0, n).ToList();
                while (alive.Count > 1)
                {
                    int a = -1, b = -1; double top = double.MinValue;
                    for (int x = 0; x < alive.Count; x++) for (int y = x + 1; y < alive.Count; y++) if (link[alive[x], alive[y]] > top) { top = link[alive[x], alive[y]]; a = alive[x]; b = alive[y]; }
                    if (top < SameVoice) break;
                    foreach (int k in alive) if (k != a && k != b) link[a, k] = link[k, a] = (link[a, k] * members[a].Count + link[b, k] * members[b].Count) / (members[a].Count + members[b].Count);
                    members[a].AddRange(members[b]); alive.Remove(b);
                }
                var clusters = alive.Select(k => members[k].Select(i => reliable[i]).ToList()).ToList();
                var centroids = clusters.Select(c => Centroid(c)).ToList();
                foreach (var turn in printed.Except(reliable)) clusters[Enumerable.Range(0, centroids.Count).OrderByDescending(k => Similarity(centroids[k], turn.VoiceEmbedding)).First()].Add(turn);
                // Number speakers by first appearance; keep names from introductions or earlier corrections.
                int number = 0;
                foreach (var cluster in clusters.OrderBy(c => c.Min(s => s.StartFrame)))
                {
                    string id = "Speaker " + (++number);
                    string name = cluster.Where(s => !String.IsNullOrWhiteSpace(s.Introduction) && !s.Introduction.Contains(",")).Select(s => s.Introduction).FirstOrDefault()
                        ?? cluster.Select(s => s.SpeakerLabel).Where(l => !Generic(l)).GroupBy(l => l).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
                    foreach (var s in cluster) { s.VoiceId = id; s.SpeakerLabel = name ?? ""; }
                    if (name != null && !note.Participants.Contains(name)) note.Participants.Add(name);
                }
                foreach (var turn in turns.Where(s => !Printed(s)))
                {
                    var nearest = printed.Select(s => new { Segment = s, Gap = Math.Max(0, Math.Max(s.StartFrame - (turn.StartFrame + turn.Frames), turn.StartFrame - (s.StartFrame + s.Frames))) / 16000.0 })
                        .OrderBy(x => x.Gap).First();
                    if (nearest.Gap <= 1.5) { turn.VoiceId = nearest.Segment.VoiceId; turn.SpeakerLabel = nearest.Segment.SpeakerLabel; }
                    else { turn.VoiceId = ""; turn.SpeakerLabel = "Unassigned speaker"; }
                }
            }
        }
        public static string ReviewIndex(NoteDocument note)
        {
            var voices = note.Segments.Where(s => !String.IsNullOrEmpty(s.VoiceId)).GroupBy(s => s.VoiceId).ToArray();
            if (voices.Length == 0) return "";
            return "Speakers - review names and voice samples in Correct speaker labels\n" + String.Join("\n", voices.Select(g =>
            {
                var first = g.OrderBy(s => s.StartFrame).First();
                return (String.IsNullOrWhiteSpace(first.SpeakerLabel) ? g.Key + " (name needed)" : first.SpeakerLabel + " (suggested)") + ": " + String.Join(" ", g.Take(2).Select(s => s.RawText));
            })) + "\n\n";
        }
    }
}
