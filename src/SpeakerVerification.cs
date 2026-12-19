using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Notewll
{
    static class SpeakerVerification
    {
        // --speaker-check <turns.json>: replays recognized call turns (with known speakers) through
        // live labeling and the after-meeting regrouping, and reports how many turns land with the right person.
        internal static void Run(string path)
        {
            var turns = (object[])new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue }.DeserializeObject(File.ReadAllText(path));
            var note = new NoteDocument { Mode = "Both", Kind = "Meeting", Segments = new List<NoteSegment>(), Participants = new List<string>() };
            var truth = new Dictionary<NoteSegment, string>();
            var me = new NoteSegment { Source = "Microphone", RawText = "Hi all, I am Dana.", Text = "Hi all, I am Dana.", Complete = true, Frames = 32000, VoiceEmbedding = new double[256] }; MeetingVoices.Assign(note, me); note.Segments.Add(me);
            foreach (Dictionary<string, object> t in turns)
            {
                double start = Convert.ToDouble(t["start"]), end = Convert.ToDouble(t["end"]);
                var emb = t["emb"] as object[];
                var turn = new NoteSegment { Source = "Computer", StartFrame = (long)(start * 16000), Frames = (int)((end - start) * 16000), RawText = (string)t["text"], Text = (string)t["text"], Complete = true, VoiceEmbedding = emb == null ? null : emb.Select(Convert.ToDouble).ToArray() };
                MeetingVoices.Assign(note, turn); note.Segments.Add(turn); truth[turn] = (string)t["truth"];
            }
            string live = Score(truth);
            MeetingVoices.Regroup(note);
            var mic = note.Segments[0];
            if (!String.IsNullOrEmpty(mic.VoiceId) || note.UserName != "Dana") throw new Exception("Microphone was treated as a call participant.");
            Console.WriteLine("live: " + live);
            Console.WriteLine("after meeting: " + Score(truth));
            foreach (var s in truth.Keys) Console.WriteLine(String.Format("{0,6:0.0}s {1} {2,-10} {3}", s.StartFrame / 16000.0, truth[s], String.IsNullOrEmpty(s.VoiceId) ? "-" : s.VoiceId, s.RawText));
        }
        static string Score(Dictionary<NoteSegment, string> truth)
        {
            // Each speaker found counts for the true person most of its turns belong to.
            var groups = truth.Keys.Where(s => !String.IsNullOrEmpty(s.VoiceId)).GroupBy(s => s.VoiceId).ToList();
            int right = groups.Sum(g => g.GroupBy(s => truth[s]).Max(x => x.Count()));
            return right + "/" + truth.Count + " turns right, " + groups.Count + " speakers found, " + truth.Keys.Count(s => String.IsNullOrEmpty(s.VoiceId)) + " unassigned";
        }
    }
}
