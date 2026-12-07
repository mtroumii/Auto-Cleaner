using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Auto_Cleaner
{
    using System.Globalization;
    using System.Reflection;
    using System.Reflection.Emit;

    using System.Globalization;
    using System.Linq.Expressions;
    using System.Reflection;
    using System.Reflection.Emit;

    public static class CsvClassBuilder
    {
        // 1. Genere la classe a partir de l'en-tete et de la liste de types
        public static Type BuildType(string path, IReadOnlyList<Type> types, char sep = ',')
        {
            var header = ReadHeader(path, sep);

            if (header.Length != types.Count)
                throw new ArgumentException(
                    $"{header.Length} colonnes dans le CSV mais {types.Count} types fournis.");

            var asm = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("CsvDyn"), AssemblyBuilderAccess.Run);
            var tb = asm.DefineDynamicModule("Main").DefineType("Row", TypeAttributes.Public | TypeAttributes.Class);

            for (int i = 0; i < header.Length; i++)
                AddProperty(tb, header[i], types[i]);

            return tb.CreateType();
        }

        // 2. Remplit les instances a partir du type genere
        public static List<object> Load(string path, Type rowType, char sep = ',')
        {
            var header = ReadHeader(path, sep);
            var props = header.Select(h => rowType.GetProperty(h)
                ?? throw new ArgumentException($"Propriete '{h}' absente du type.")).ToArray();

            var factory = Expression.Lambda<Func<object>>(Expression.New(rowType)).Compile();

            var rows = new List<object>();
            foreach (var line in File.ReadLines(path).Skip(1))
            {
                var c = line.Split(sep);
                if (c.Length != props.Length) continue;

                object row = factory();
                for (int i = 0; i < props.Length; i++)
                    props[i].SetValue(row, Parse(c[i], props[i].PropertyType));
                rows.Add(row);
            }
            return rows;
        }

        // ---- utilitaires ----

        static string[] ReadHeader(string path, char sep) =>
            File.ReadLines(path).First().Split(sep).Select(Sanitize).ToArray();

        static string Sanitize(string name)
        {
            var s = new string(name.Trim().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
            return s.Length == 0 || char.IsDigit(s[0]) ? "C_" + s : s;
        }

        static object? Parse(string s, Type t)
        {
            if (t == typeof(string)) return s;

            var underlying = Nullable.GetUnderlyingType(t);
            if (string.IsNullOrWhiteSpace(s))
                return underlying != null ? null : Activator.CreateInstance(t);

            try { return Convert.ChangeType(s, underlying ?? t, CultureInfo.InvariantCulture); }
            catch { return underlying != null ? null : Activator.CreateInstance(t); }
        }

        static void AddProperty(TypeBuilder tb, string name, Type type)
        {
            var field = tb.DefineField("_" + name, type, FieldAttributes.Private);
            var prop = tb.DefineProperty(name, PropertyAttributes.None, type, null);
            var attrs = MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig;

            var get = tb.DefineMethod("get_" + name, attrs, type, Type.EmptyTypes);
            var il = get.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, field); il.Emit(OpCodes.Ret);

            var set = tb.DefineMethod("set_" + name, attrs, null, new[] { type });
            il = set.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Stfld, field); il.Emit(OpCodes.Ret);

            prop.SetGetMethod(get);
            prop.SetSetMethod(set);
        }
    }
}
