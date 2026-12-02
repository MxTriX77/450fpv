using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Fpv450.Input.Radio
{
    /// <summary>
    /// The app's settings files (APP-05): setup.json, quality.json, calibration.json and fc-settings.json in the user's
    /// profile folder, each one JSON object with its "format". Saving writes a temporary file and swaps it in, so a crash
    /// never leaves half a file. Loading never throws: a missing file gives nothing to read and no problem; one that cannot
    /// be read, is empty, is not JSON or is another file gives nothing to read and its reason; a member that is missing or
    /// cannot be read takes its default, with its reason. The store words the reasons as its one message, and its caller
    /// logs or shows it. Engine-free, so the tests run outside Unity.
    /// </summary>
    public static class JsonStore
    {
        public static void Save(string path, string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>The file's object; null when there is no file, or, with the reason in problems, when it cannot be read.</summary>
        public static Dictionary<string, object> Load(string path, List<string> problems, params string[] formats)
        {
            if (!File.Exists(path)) return null;
            try
            {
                return Parse(File.ReadAllText(path, Encoding.UTF8), formats);
            }
            catch (Exception e)
            {
                problems.Add(e.Message);
                return null;
            }
        }

        /// <summary>The object of a file's text when its "format" is one of formats (the first is today's); throws otherwise.</summary>
        public static Dictionary<string, object> Parse(string text, params string[] formats)
        {
            if (text.Trim().Length == 0) throw new FormatException("the file is empty");
            Dictionary<string, object> o = JsonRead.Object(MiniJson.Parse(text), "the file");
            if (Array.IndexOf(formats, JsonRead.Text(o, "format")) < 0) throw new FormatException("the file is not " + formats[0]);
            return o;
        }

        /// <summary>read's value; or fallback, with the reason in problems, when read finds its member missing or unreadable.</summary>
        public static T Field<T>(List<string> problems, T fallback, Func<T> read)
        {
            try
            {
                return read();
            }
            catch (FormatException e)
            {
                problems.Add(e.Message);
                return fallback;
            }
        }

        /// <summary>The store's one message, or null when nothing went wrong: whole when the file gave nothing to read.</summary>
        public static string Message(string fileName, List<string> problems, bool whole, string outcome) =>
            problems.Count == 0 ? null
                : fileName + (whole ? " could not be read (" : " could not be read in part (") + string.Join("; ", problems) + "): " + outcome;
    }
}
