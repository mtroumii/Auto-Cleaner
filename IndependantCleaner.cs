using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Auto_Cleaner
{

    using System.Globalization;
    using System.Reflection;
    using System.Text;

    //public enum ReplacementType { Mean, Median, Mode, Min, Max, Zero, Previous }

    public class IndependantCleaner
    {
        private readonly List<object> _rows;
        private readonly PropertyInfo[] _props;
        private readonly string _path;
        private readonly char _sep;




        private readonly HashSet<object> _deletedRows = new(ReferenceEqualityComparer.Instance);
        public IndependantCleaner(List<object> rows, Type rowType, string path, char sep = ',')
        {
            _rows = rows;
            _path = path;
            _sep = sep;
            // MetadataToken garantit l'ordre de declaration (= ordre des colonnes du CSV)
            _props = rowType.GetProperties().OrderBy(p => p.MetadataToken).ToArray();
        }

        public int RowCount => _rows.Count;

        public PropertyInfo[] GetPropertyInfos()
        {
            return this._props; 
        }
        public ColumnCleaner GetColumn(int i)
        {
            if (i < 0 || i >= _props.Length)
                throw new ArgumentOutOfRangeException(nameof(i), $"Colonne {i} inexistante (0 a {_props.Length - 1}).");
            return new ColumnCleaner(this, _rows, _props[i]);
        }

        // Supprime les lignes dont la colonne i est vide
        public IndependantCleaner DropRows(int columnIndex)
        {
            var p = GetColumn(columnIndex).Property;
            _deletedRows.Add(_rows.Where(r => ColumnCleaner.IsMissing(p.GetValue(r))));
            return this;
        }

        // Ecrit les donnees dans le CSV (par defaut : le fichier d'origine)
        public IndependantCleaner Save(string? path = null)
        {
            string target = path ?? _path;
            string tmp = target + ".tmp";

            using (var w = new StreamWriter(tmp, false, new UTF8Encoding(false)))
            {
                w.WriteLine(string.Join(_sep, _props.Select(p => Escape(p.Name))));

                var sb = new StringBuilder();
                foreach (var r in _rows)
                {
                    if (_deletedRows.Contains(r)) continue; 


                    sb.Clear();
                    for (int i = 0; i < _props.Length; i++)
                    {
                        if (i > 0) sb.Append(_sep);
                        sb.Append(Escape(Format(_props[i].GetValue(r))));
                    }
                    w.WriteLine(sb.ToString());
                }
            }

            // Le fichier final n'est remplace qu'une fois l'ecriture terminee sans erreur
            File.Move(tmp, target, overwrite: true);
            return this;
        }

        private static string Format(object? v) => v switch
        {
            null => "",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => v.ToString() ?? ""
        };
























        public double CalculateNorme(int indexRow)
        {
            if (indexRow < 0 || indexRow >= _rows.Count)
                throw new ArgumentOutOfRangeException(nameof(indexRow));

            var row = _rows[indexRow];
            double sumOfSquares = 0;

            foreach (var p in _props)
            {
                // On ignore les colonnes non numériques (string, string?, bool, etc.)
                var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                if (!IsNumeric(type))
                    continue;

                var value = p.GetValue(row);

                // On ignore les valeurs manquantes
                if (ColumnCleaner.IsMissing(value))
                    continue;

                double x = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                sumOfSquares += x * x;
            }

            return Math.Sqrt(sumOfSquares);
        }
      
        private static bool IsNumeric(Type t) =>
            Type.GetTypeCode(t) is TypeCode.Byte or TypeCode.SByte
                or TypeCode.Int16 or TypeCode.UInt16
                or TypeCode.Int32 or TypeCode.UInt32
                or TypeCode.Int64 or TypeCode.UInt64
                or TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
        private string Escape(string s) =>
            s.IndexOfAny(new[] { _sep, '"', '\n', '\r' }) >= 0
                ? "\"" + s.Replace("\"", "\"\"") + "\""
                : s;
    }

    //public class ColumnCleaner
    //{
    //    private readonly IndependantCleaner _parent;
    //    private readonly List<object> _rows;
    //    internal PropertyInfo Property { get; }

    //    internal ColumnCleaner(IndependantCleaner parent, List<object> rows, PropertyInfo prop)
    //    {
    //        _parent = parent; _rows = rows; Property = prop;
    //    }

    //    public IndependantCleaner ReplaceWith(ReplacementType type)
    //    {
    //        var target = Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;

    //        // Previous : on reprend la derniere valeur connue (les vides en tete restent vides)
    //        if (type == ReplacementType.Previous)
    //        {
    //            object? last = null;
    //            foreach (var r in _rows)
    //            {
    //                var v = Property.GetValue(r);
    //                if (IsMissing(v)) { if (last != null) Property.SetValue(r, last); }
    //                else last = v;
    //            }
    //            return _parent;
    //        }

    //        var present = _rows.Select(r => Property.GetValue(r)).Where(v => !IsMissing(v)).ToList();
    //        if (present.Count == 0)
    //            throw new InvalidOperationException($"Colonne '{Property.Name}' : aucune valeur pour calculer le remplacement.");

    //        object fill;
    //        if (type == ReplacementType.Mode)
    //        {
    //            fill = present.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Key!;
    //        }
    //        else
    //        {
    //            if (!IsNumeric(target))
    //                throw new NotSupportedException($"{type} n'est pas supporte pour le type {target.Name} (seuls Mode et Previous le sont).");

    //            var nums = present.Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture)).OrderBy(x => x).ToList();
    //            double d = type switch
    //            {
    //                ReplacementType.Mean => nums.Average(),
    //                ReplacementType.Median => nums.Count % 2 == 1
    //                                            ? nums[nums.Count / 2]
    //                                            : (nums[nums.Count / 2 - 1] + nums[nums.Count / 2]) / 2,
    //                ReplacementType.Min => nums[0],
    //                ReplacementType.Max => nums[^1],
    //                ReplacementType.Zero => 0,
    //                _ => throw new NotSupportedException()
    //            };
    //            fill = Convert.ChangeType(d, target, CultureInfo.InvariantCulture);
    //        }

    //        Apply(fill);
    //        return _parent;
    //    }

    //    public IndependantCleaner ReplaceWith(object constant)
    //    {
    //        var target = Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;
    //        Apply(Convert.ChangeType(constant, target, CultureInfo.InvariantCulture));
    //        return _parent;
    //    }

    //    private void Apply(object fill)
    //    {
    //        foreach (var r in _rows)
    //            if (IsMissing(Property.GetValue(r)))
    //                Property.SetValue(r, fill);
    //    }

    //    internal static bool IsMissing(object? v) =>
    //        v == null || (v is string s && string.IsNullOrWhiteSpace(s));

    //    private static bool IsNumeric(Type t) => Type.GetTypeCode(t) is
    //        TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or
    //        TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or
    //        TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
    //}
}
