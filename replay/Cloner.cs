using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace SpiritIslandReplay
{
    /// Copies a whole running game (rules, state, and coroutines that wait in the middle of a card) at any moment,
    /// so that an answer can be tried and taken back. It knows nothing about the game: it copies every object it reaches.
    public sealed class Cloner
    {
        /// The copy of every object, found by the object itself. One thread uses the same table for all its copies: to make it grow again each time costs more than the rest.
        sealed class Pairs
        {
            object[] _from = new object[1 << 16], _to = new object[1 << 16];
            public int Count;

            /// The number of an object is made from where it lies, and those that belong together lie side by side. So it is stirred first.
            int Place(object o)
            {
                uint h = (uint)RuntimeHelpers.GetHashCode(o); h ^= h >> 16; h *= 0x85EBCA6B; h ^= h >> 13;
                var from = _from; int last = from.Length - 1, i = (int)h & last; while (from[i] != null && !ReferenceEquals(from[i], o)) i = i + 1 & last; return i;
            }
            public object Find(object o) => _to[Place(o)];
            public void Add(object o, object copy)
            {
                if (Count * 2 > _from.Length)
                {
                    object[] from = _from, to = _to; _from = new object[from.Length * 2]; _to = new object[from.Length * 2];
                    for (int k = 0; k < from.Length; k++) if (from[k] != null) { int j = Place(from[k]); _from[j] = from[k]; _to[j] = to[k]; }
                }
                int i = Place(o); if (_from[i] == null) Count++;
                _from[i] = o; _to[i] = copy;
            }
            public void Clear() { Array.Clear(_from, 0, _from.Length); Array.Clear(_to, 0, _to.Length); Count = 0; }
        }

        delegate void Fix(object o, Cloner c);
        delegate void FixRef<T>(ref T v, Cloner c);
        enum Way { Share, Copy }
        sealed class Plan { public Type Of; public Way Way; public Fix Fix; public Action<object> Rehash; }

        static readonly Dictionary<Type, Plan> Plans = new Dictionary<Type, Plan>();
        static readonly Func<object, object> Shallow = (Func<object, object>)Delegate.CreateDelegate(typeof(Func<object, object>), typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic));
        static readonly MethodInfo MapMethod = typeof(Cloner).GetMethod(nameof(Map));
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        readonly Pairs _map = new Pairs();
        readonly Stack<(object, Plan)> _todo = new Stack<(object, Plan)>();
        readonly List<(object, Plan)> _hashes = new List<(object, Plan)>();
        [ThreadStatic] static Cloner _mine;

        public static T Clone<T>(T root, params object[] shared) where T : class => Clone(root, out _, shared);
        public static T Clone<T>(T root, out int objects, params object[] shared) where T : class
        {
            var c = _mine ?? (_mine = new Cloner());
            try
            {
                foreach (var s in shared) if (s != null) c._map.Add(s, s);
                var r = (T)c.Map(root);
                while (c._todo.Count > 0) { var (o, p) = c._todo.Pop(); p.Fix(o, c); }
                foreach (var (o, p) in c._hashes) p.Rehash(o);
                objects = c._map.Count; return r;
            }
            finally { c._map.Clear(); c._todo.Clear(); c._hashes.Clear(); }
        }

        public object Map(object o)
        {
            if (o == null) return null;
            var p = PlanOf(o.GetType());
            if (p.Way == Way.Share) return o;
            var m = _map.Find(o); if (m != null) return m;
            m = Shallow(o);
            _map.Add(o, m);
            if (p.Fix != null) _todo.Push((m, p));
            if (p.Rehash != null) _hashes.Add((m, p));
            return m;
        }

        static bool Shared(Type t) => t == typeof(string) || typeof(MemberInfo).IsAssignableFrom(t) || typeof(Assembly).IsAssignableFrom(t) || typeof(Module).IsAssignableFrom(t)
            || t.IsPointer || t == typeof(System.Threading.Thread) || t.FullName.StartsWith("System.Text.RegularExpressions.") || t.FullName.StartsWith("System.Globalization.") || t.FullName.StartsWith("System.Text.Encoding");

        static bool HasRefs(Type t)
        {
            if (!t.IsValueType) return !t.IsPointer;
            if (t.IsPrimitive || t.IsEnum || t == typeof(decimal)) return false;
            foreach (var f in Fields(t)) if (f.FieldType != t && HasRefs(f.FieldType)) return true;
            return false;
        }

        static IEnumerable<FieldInfo> Fields(Type t) { for (; t != null && t != typeof(object); t = t.BaseType) foreach (var f in t.GetFields(All)) yield return f; }

        static readonly Plan[] Last = new Plan[1024];    // those that were looked up last: to ask the table every time costs too much
        static Plan PlanOf(Type t)
        {
            int at = (int)((long)t.TypeHandle.Value >> 4) & Last.Length - 1; var last = Last[at];
            return last != null && ReferenceEquals(last.Of, t) ? last : Last[at] = Look(t);
        }
        static Plan Look(Type t)
        {
            lock (Plans)
            {
                if (Plans.TryGetValue(t, out var p)) return p;
                p = new Plan { Of = t };
                if (Shared(t)) p.Way = Way.Share;
                else
                {
                    p.Way = Way.Copy;
                    if (t.IsArray)
                    {
                        var e = t.GetElementType();
                        if (HasRefs(e))
                        {
                            if (t.GetArrayRank() != 1) throw new NotSupportedException(t.FullName);
                            p.Fix = (Fix)typeof(Cloner).GetMethod(e.IsValueType ? nameof(FixValues) : nameof(FixObjects), BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(e).CreateDelegate(typeof(Fix));
                        }
                    }
                    else if (typeof(Delegate).IsAssignableFrom(t)) p.Fix = FixDelegate;
                    else
                    {
                        p.Fix = Emit(t);
                        p.Rehash = Rehasher(t);
                        if (t.Name.StartsWith("ConditionalWeakTable") || t.Name.StartsWith("ConcurrentDictionary") || t == typeof(Hashtable)) throw new NotSupportedException(t.FullName);
                    }
                }
                return Plans[t] = p;
            }
        }

        static void FixObjects<T>(object o, Cloner c) where T : class { var a = (T[])o; for (int i = 0; i < a.Length; i++) if (a[i] != null) a[i] = (T)c.Map(a[i]); }
        static class ValueFix<T> { public static readonly FixRef<T> F = (FixRef<T>)EmitValue(typeof(T)).CreateDelegate(typeof(FixRef<T>)); }
        static void FixValues<T>(object o, Cloner c) { var a = (T[])o; var f = ValueFix<T>.F; for (int i = 0; i < a.Length; i++) f(ref a[i], c); }

        // A delegate is copied by making the same one for the copied target.
        static readonly FieldInfo Target = typeof(Delegate).GetField("m_target", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(Delegate).GetField("_target", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo Many = typeof(MulticastDelegate).GetField("delegates", BindingFlags.Instance | BindingFlags.NonPublic);
        static void FixDelegate(object o, Cloner c)
        {
            var t = Target.GetValue(o);
            if (t != null) { var n = c.Map(t); if (!ReferenceEquals(n, t)) Target.SetValue(o, n); }
            if (Many?.GetValue(o) is Delegate[] d) Many.SetValue(o, c.Map(d));
        }

        static Fix Emit(Type t)
        {
            bool any = false; foreach (var f in Fields(t)) if (HasRefs(f.FieldType)) any = true;
            if (!any) return null;
            var m = new DynamicMethod("fix", typeof(void), new[] { typeof(object), typeof(Cloner) }, typeof(Cloner).Module, true);
            var il = m.GetILGenerator();
            var self = il.DeclareLocal(t.IsValueType ? t.MakeByRefType() : t);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(t.IsValueType ? OpCodes.Unbox : OpCodes.Castclass, t);
            il.Emit(OpCodes.Stloc, self);
            Body(il, t, () => il.Emit(OpCodes.Ldloc, self));
            il.Emit(OpCodes.Ret);
            return (Fix)m.CreateDelegate(typeof(Fix));
        }

        static DynamicMethod EmitValue(Type t)
        {
            var m = new DynamicMethod("fixv", typeof(void), new[] { t.MakeByRefType(), typeof(Cloner) }, typeof(Cloner).Module, true);
            var il = m.GetILGenerator();
            Body(il, t, () => il.Emit(OpCodes.Ldarg_0));
            il.Emit(OpCodes.Ret);
            return m;
        }

        static void Body(ILGenerator il, Type t, Action self)
        {
            foreach (var f in Fields(t))
            {
                if (!HasRefs(f.FieldType)) continue;
                if (f.FieldType.IsValueType) { Body(il, f.FieldType, () => { self(); il.Emit(OpCodes.Ldflda, f); }); continue; }
                if (f.FieldType == typeof(string)) continue;
                var skip = il.DefineLabel();
                self(); il.Emit(OpCodes.Ldfld, f); il.Emit(OpCodes.Brfalse, skip);
                self();
                il.Emit(OpCodes.Ldarg_1);
                self(); il.Emit(OpCodes.Ldfld, f);
                il.Emit(OpCodes.Call, MapMethod);
                if (f.FieldType != typeof(object)) il.Emit(OpCodes.Castclass, f.FieldType);
                il.Emit(OpCodes.Stfld, f);
                il.MarkLabel(skip);
            }
        }

        // Tables keyed by objects find them by a number that differs for the copy, so the buckets are made again. The order stays.
        // LINQ has tables of its own, which count when a coroutine waits in the middle of a query (Distinct, Except, Join ...).
        static Action<object> Rehasher(Type t)
        {
            if (!t.IsGenericType) return null;
            var a = t.GetGenericArguments(); var k = a[0];
            if (k == typeof(string) || k.IsPrimitive || k.IsEnum || typeof(MemberInfo).IsAssignableFrom(k)) return null;
            switch (t.GetGenericTypeDefinition().FullName)
            {
                case "System.Collections.Generic.Dictionary`2": return Table(t, k, "entries", "count", "key", false);
                case "System.Collections.Generic.HashSet`1": return Table(t, k, "slots", "lastIndex", "value", true);
                case "System.Linq.Set`1": return Table(t, k, "slots", "count", "value", true);
                case "System.Linq.Lookup`2": return (Action<object>)Make(nameof(Groups), k).Invoke(null, new object[] { t });
                default: return null;
            }
        }
        static MethodInfo Make(string name, Type key) => typeof(Cloner).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(key);
        static FieldInfo F(Type t, string n) => t.GetField("_" + n, All) ?? t.GetField("m_" + n, All) ?? t.GetField(n, All) ?? throw new MissingFieldException(t.FullName, n);

        /// Puts every entry back into the bucket where its key is looked for now: made for each kind of table, because to reach the entries by reflection takes longer than all else.
        static Action<object> Table(Type t, Type k, string entries, string count, string key, bool set)
        {
            // .NET's older tables mark an empty bucket with -1, the others with 0 and count from 1
            int one = set || OneBased() ? 1 : 0; FieldInfo all = F(t, entries); var e = all.FieldType.GetElementType(); FieldInfo hash = F(e, "hashCode"), next = F(e, "next");
            var m = new DynamicMethod("rehash", typeof(void), new[] { typeof(object) }, typeof(Cloner).Module, true); var il = m.GetILGenerator();
            var table = il.DeclareLocal(t); var buckets = il.DeclareLocal(typeof(int[])); var list = il.DeclareLocal(all.FieldType); var i = il.DeclareLocal(typeof(int)); var at = il.DeclareLocal(e.MakeByRefType()); var h = il.DeclareLocal(typeof(int));
            Label loop = il.DefineLabel(), skip = il.DefineLabel(), end = il.DefineLabel();
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, t); il.Emit(OpCodes.Stloc, table);
            il.Emit(OpCodes.Ldloc, table); il.Emit(OpCodes.Ldfld, F(t, "buckets")); il.Emit(OpCodes.Stloc, buckets); il.Emit(OpCodes.Ldloc, buckets); il.Emit(OpCodes.Brfalse, end);
            il.Emit(OpCodes.Ldloc, buckets); il.Emit(OpCodes.Ldc_I4, one); il.Emit(OpCodes.Call, typeof(Cloner).GetMethod(nameof(Empty), BindingFlags.Static | BindingFlags.NonPublic));
            il.Emit(OpCodes.Ldloc, table); il.Emit(OpCodes.Ldfld, all); il.Emit(OpCodes.Stloc, list); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Stloc, i);
            il.MarkLabel(loop); il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldloc, table); il.Emit(OpCodes.Ldfld, F(t, count)); il.Emit(OpCodes.Bge, end);
            il.Emit(OpCodes.Ldloc, list); il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldelema, e); il.Emit(OpCodes.Stloc, at);
            il.Emit(OpCodes.Ldloc, at); il.Emit(OpCodes.Ldfld, hash); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Blt, skip);
            il.Emit(OpCodes.Ldloc, at); il.Emit(OpCodes.Ldfld, F(e, key)); il.Emit(OpCodes.Ldloc, table); il.Emit(OpCodes.Ldfld, F(t, "comparer")); il.Emit(OpCodes.Call, Make(nameof(Hash), k)); il.Emit(OpCodes.Stloc, h);
            il.Emit(OpCodes.Ldloc, at); il.Emit(OpCodes.Ldloc, h); il.Emit(OpCodes.Stfld, hash);
            il.Emit(OpCodes.Ldloc, at); il.Emit(OpCodes.Ldloc, buckets); il.Emit(OpCodes.Ldloc, h); il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldc_I4, one); il.Emit(OpCodes.Call, typeof(Cloner).GetMethod(nameof(First), BindingFlags.Static | BindingFlags.NonPublic)); il.Emit(OpCodes.Stfld, next);
            il.MarkLabel(skip); il.Emit(OpCodes.Ldloc, i); il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Add); il.Emit(OpCodes.Stloc, i); il.Emit(OpCodes.Br, loop);
            il.MarkLabel(end); il.Emit(OpCodes.Ret);
            return (Action<object>)m.CreateDelegate(typeof(Action<object>));
        }
        static void Empty(int[] buckets, int one) { for (int i = 0; i < buckets.Length; i++) buckets[i] = one - 1; }
        static int Hash<K>(K key, IEqualityComparer<K> by) => key == null ? 0 : (by ?? EqualityComparer<K>.Default).GetHashCode(key) & 0x7FFFFFFF;
        /// Puts this entry first in its bucket and gives the one that was.
        static int First(int[] buckets, int hash, int entry, int one) { int at = hash % buckets.Length, was = buckets[at] - one; buckets[at] = entry + one; return was; }
        static Action<object> Groups<K>(Type t)
        {
            FieldInfo groups = F(t, "groupings"), last = F(t, "lastGrouping"), comparer = F(t, "comparer"); var e = last.FieldType;
            FieldInfo key = F(e, "key"), hash = F(e, "hashCode"), inBucket = F(e, "hashNext"), next = F(e, "next");
            return o =>
            {
                var b = (Array)groups.GetValue(o); object end = last.GetValue(o), g = end; if (end == null) return;
                var cmp = (IEqualityComparer<K>)comparer.GetValue(o) ?? EqualityComparer<K>.Default;
                Array.Clear(b, 0, b.Length);
                do
                {
                    g = next.GetValue(g); var k = (K)key.GetValue(g);
                    int h = k == null ? 0 : cmp.GetHashCode(k) & 0x7FFFFFFF, at = h % b.Length;
                    hash.SetValue(g, h); inBucket.SetValue(g, b.GetValue(at)); b.SetValue(g, at);
                } while (g != end);
            };
        }
        static bool? _oneBased;
        static bool OneBased()
        {
            if (_oneBased == null) { var b = (int[])F(typeof(Dictionary<int, int>), "buckets").GetValue(new Dictionary<int, int>(3)); _oneBased = b[0] == 0; }
            return _oneBased.Value;
        }
    }
}
