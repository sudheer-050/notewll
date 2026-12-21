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
            // Echo: the microphone repeats a call line (speakers, no headphones) and also carries the user's own line.
            var callLine = note.Segments.First(s => s.Source == "Computer" && s.RawText.Length > 30);
            var echo = new NoteSegment { Source = "Microphone", StartFrame = callLine.StartFrame + 8000, Frames = callLine.Frames, RawText = callLine.RawText.ToUpperInvariant(), Text = callLine.RawText, Complete = true };
            var own = new NoteSegment { Source = "Microphone", StartFrame = callLine.StartFrame, Frames = callLine.Frames, RawText = "I think we should move the deadline to Friday.", Text = "I think we should move the deadline to Friday.", Complete = true };
            MeetingVoices.Assign(note, echo); note.Segments.Add(echo); MeetingVoices.Assign(note, own); note.Segments.Add(own);
            if (MeetingVoices.RemoveEchoes(note) != 1 || note.Segments.Contains(echo) || !note.Segments.Contains(own) || !note.Echoes.Contains(echo)) throw new Exception("Echo of the call was not separated from the user.");
            if (note.Segments.Where(s => s.Source == "Microphone").Any(s => !String.IsNullOrEmpty(s.VoiceId))) throw new Exception("User lines were given a call speaker.");
            Console.WriteLine("echo: call audio heard by the microphone removed, your own line kept");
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
