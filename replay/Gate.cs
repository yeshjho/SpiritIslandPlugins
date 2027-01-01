using System;
using Handelabra;

namespace SpiritIslandReplay
{
    /// The only door between the plugin and the rules of one version of the game. Every version has its own copy of this library, of the
    /// rules and so of all their types. That is why only types of the runtime itself go through here.
    public static class Gate
    {
        // the rules write down every step they take, to the console when nobody listens
        static Gate()
        {
            if (typeof(Log).Assembly.GetName().Name == "EngineCommon") return;      // the running game's own
            Log.Silent = true;
            Log.WarningDelegate = Log.ErrorDelegate = s => { };
        }

        /// "make"    the finished game, progress (0 to 1), cancel, and how many answers in a row have led no further (since 1.0.1)  ->  a tape as bytes: when
        ///           it was cancelled, one that goes as far as it had come
        /// "shadow"  a tape as bytes  ->  another function like this one:
        ///     "before"  the number of an answer  ->  { the state before it is given, whether the game can be left there }
        ///     "open"    the number of an answer  ->  the state to open the game there, or null
        ///     "next"    the number of an answer  ->  { the first state from there on that can be opened, the answer that comes next there }
        ///     "previous"  the number of an answer  ->  { the last state before it that can be opened, the answer that comes next there }
        ///     "order"   the number of an answer  ->  the order of all things there: lists of names, each with a name
        ///     "stays"   the number of an answer where the players had opened the game again, the one where it was opened last here  ->  whether
        ///               it can go on there instead
        /// Copies that were made before stay as they are: more may be added here, but nothing may change.
        public static object Call(string what, object[] with)
        {
            switch (what)
            {
                case "make": return Tape.Make((byte[])with[0], (Action<float>)with[1], (Func<bool>)with[2], with.Length > 3 ? (Action<int>)with[3] : null).ToBytes();
                case "shadow":
                    var shadow = new Shadow(Tape.From((byte[])with[0]));
                    return (Func<string, object[], object>)((w, a) =>
                    {
                        switch (w)
                        {
                            case "before": var now = shadow.Before((int)a[0], out bool saved); return new object[] { now, saved };
                            case "open": return shadow.Open((int)a[0]);
                            case "next": var state = shadow.Next((int)a[0], out int next); return new object[] { state, next };
                            case "previous": var earlier = shadow.Previous((int)a[0], out int previous); return new object[] { earlier, previous };
                            case "order": return shadow.Order((int)a[0]);
                            case "stays": return shadow.Stays((int)a[0], (int)a[1]);
                        }
                        throw new ArgumentException(w);
                    });
            }
            throw new ArgumentException(what);
        }
    }
}
