using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Handelabra;
using Handelabra.SpiritIsland.Engine.Model;

namespace SpiritIslandReplay
{
    /// A saved game names the rules it belongs to. Several copies of the rules can be loaded at the same time (one for each version of the
    /// game, under a name of its own), and each of them reads a saved game as its own.
    sealed class Names : SerializationBinder
    {
        static readonly Dictionary<string, Type> Known = new Dictionary<string, Type>();

        static Assembly Own(AssemblyName n) =>
            n.Name.StartsWith("SpiritIslandEngine") ? typeof(Game).Assembly : n.Name.StartsWith("EngineCommon") ? typeof(SerializableRandom).Assembly : Assembly.Load(n);

        public override Type BindToType(string assembly, string type)
        {
            if (type == "System.Random") return typeof(SerializableRandom);       // the game does the same
            string name = type + ", " + assembly;
            lock (Known)
            {
                if (!Known.TryGetValue(name, out var t)) Known[name] = t = Type.GetType(name, Own, null, false);
                return t;
            }
        }
    }
}
