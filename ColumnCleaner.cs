using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Auto_Cleaner
{
    public class ColumnCleaner
    {
        private readonly IndependantCleaner _parent;
        private readonly List<object> _rows;
        internal PropertyInfo Property { get; }

        internal ColumnCleaner(IndependantCleaner parent, List<object> rows, PropertyInfo prop)
        {
            _parent = parent; _rows = rows; Property = prop;
        }

        // Remplace les null par une valeur CALCULEE selon la methode choisie
        public IndependantCleaner ReplaceNullValueWith(ReplacementType method)
        {
            var target = Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;

            // Previous : derniere valeur connue (les vides en tete restent vides)
            if (method == ReplacementType.Previous)
            {
                object? last = null;
                foreach (var r in _rows)
                {
                    var v = Property.GetValue(r);
                    if (IsMissing(v)) { if (last != null) Property.SetValue(r, last); }
                    else last = v;
                }
                return _parent;
            }

            var present = _rows.Select(r => Property.GetValue(r)).Where(v => !IsMissing(v)).ToList();
            if (present.Count == 0)
                throw new InvalidOperationException($"Colonne '{Property.Name}' : aucune valeur pour calculer le remplacement.");

            object fill;
            if (method == ReplacementType.Mode)
            {
                fill = present.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Key!;
            }
            else
            {
                if (!IsNumeric(target))
                    throw new NotSupportedException($"{method} n'est pas supporte pour le type {target.Name} (seuls Mode et Previous le sont).");

                var nums = present.Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture)).OrderBy(x => x).ToList();
                double d = method switch
                {
                    ReplacementType.Mean => nums.Average(),
                    ReplacementType.Median => nums.Count % 2 == 1
                                                ? nums[nums.Count / 2]
                                                : (nums[nums.Count / 2 - 1] + nums[nums.Count / 2]) / 2,
                    ReplacementType.Min => nums[0],
                    ReplacementType.Max => nums[^1],
                    ReplacementType.Zero => 0,
                    _ => throw new NotSupportedException()
                };
                fill = Convert.ChangeType(d, target, CultureInfo.InvariantCulture);
            }

            Apply(fill);
            return _parent;
        }

        // Remplace les null par une valeur FIXE
        public IndependantCleaner ReplaceNullValueWith(object constant)
        {
            var target = Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;
            Apply(Convert.ChangeType(constant, target, CultureInfo.InvariantCulture));
            return _parent;
        }

        private void Apply(object fill)
        {
            foreach (var r in _rows)
                if (IsMissing(Property.GetValue(r)))
                    Property.SetValue(r, fill);
        }

        internal static bool IsMissing(object? v) =>
            v == null || (v is string s && string.IsNullOrWhiteSpace(s));

        private static bool IsNumeric(Type t) => Type.GetTypeCode(t) is
            TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or
            TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
    }


}
