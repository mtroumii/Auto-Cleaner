using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using static System.Net.WebRequestMethods;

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


             if (method == ReplacementType.KNN_Imputer)
            {

                ApplyKnnImputer();
                 
            }
            else if (method == ReplacementType.ForWardFill)
            {
                ApplyForwardFill(); 
            }
            else if (method == ReplacementType.BackWardFill)
            {
                ApplyBackwardFill(); 
            }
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
                    //ReplacementType.KNN_Imputer => 
                    ReplacementType.Zero => 0,
                    _ => throw new NotSupportedException()
                };
                fill = Convert.ChangeType(d, target, CultureInfo.InvariantCulture);
            }

            Apply(fill);
            return _parent;
        }


        public void ApplyKnnImputer(int k = 3)
        {
            var replacements = new List<(object row, object value)>();

            foreach (var row in _rows)
            {
                // Seules les lignes dont la colonne courante est manquante sont traitées
                if (!ColumnCleaner.IsMissing(Property.GetValue(row)))
                    continue;

                object e = GetKnnValue(_rows.ToArray(), Property, k, row);

                // null = aucun voisin exploitable : la valeur reste manquante
                if (e != null)
                    replacements.Add((row, e));
            }

            // Application à la fin, pour ne pas fausser les voisins pendant le calcul
            foreach (var (row, value) in replacements)
                Property.SetValue(row, value);
        }
        // Remplace les null par une valeur FIXE
        public IndependantCleaner ReplaceNullValueWith(object constant)
        {
            var target = Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;
            Apply(Convert.ChangeType(constant, target, CultureInfo.InvariantCulture));
            return _parent;
        }

        public object GetKnnValue(object[] rows, PropertyInfo target, int k, object actualRow)
        {
            // Colonnes numériques, sauf la colonne cible
            var features =  _parent. GetPropertyInfos()
                .Where(p => p != target &&
                            IsNumeric(Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType))
                .ToList();

            // Moyenne et écart-type par colonne, pour que revenu_annuel n'écrase pas les autres
            var stats = features.ToDictionary(
                f => f,
                f =>
                {
                    var vals = rows.Select(r => f.GetValue(r))
                                   .Where(v => !ColumnCleaner.IsMissing(v))
                                   .Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture))
                                   .ToList();
                    if (vals.Count == 0) return (mean: 0.0, std: 1.0);
                    double mean = vals.Average();
                    double std = Math.Sqrt(vals.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, vals.Count - 1));
                    return (mean, std: std > 0 ? std : 1.0);
                });

            // Vecteur normalisé d'une ligne ; NaN pour une valeur manquante
            double[] ToVector(object row) => features.Select(f =>
            {
                var v = f.GetValue(row);
                return ColumnCleaner.IsMissing(v)
                    ? double.NaN
                    : (Convert.ToDouble(v, CultureInfo.InvariantCulture) - stats[f].mean) / stats[f].std;
            }).ToArray();

            // Distance = ‖A − B‖, en ignorant les colonnes manquantes d'un côté ou de l'autre
            double Distance(double[] a, double[] b)
            {
                double sumSq = 0;
                int used = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    if (double.IsNaN(a[i]) || double.IsNaN(b[i])) continue;
                    double d = a[i] - b[i];
                    sumSq += d * d;
                    used++;
                }
                if (used == 0) return double.PositiveInfinity;
                return Math.Sqrt(sumSq * a.Length / used);   // compense les colonnes ignorées
            }

            var actualVector = ToVector(actualRow);

            var nearest = rows
                .Where(r => !ReferenceEquals(r, actualRow) &&
                            !ColumnCleaner.IsMissing(target.GetValue(r)))     // voisins avec valeur connue
                .Select(r => (dist: Distance(actualVector, ToVector(r)), value: target.GetValue(r)))
                .Where(t => !double.IsInfinity(t.dist))
                .OrderBy(t => t.dist)                                          // les plus proches d'abord
                .Take(k)
                .Select(t => t.value)
                .ToList();

            if (nearest.Count == 0) return null;

            return ComputeReplacement(nearest, ReplacementType.Mean, target.PropertyType);
        }

        public IndependantCleaner ReplaceNullValueWithBasedOn(int ColumnId, ReplacementType replacementType)
        {
            var target = this.Property;                              // colonne A (celle qu'on modifie)
            var groupProp = _parent.GetColumn(ColumnId).Property;    // colonne de référence (celle passée en paramètre)

            // Cache : une seule valeur calculée par groupe
            var cache = new Dictionary<object, object>();

            foreach (var row in _rows)
            {
                // On ne traite que les valeurs manquantes de la colonne A
                if (!ColumnCleaner.IsMissing(target.GetValue(row)))
                    continue;

                var key = groupProp.GetValue(row);

                // Si la colonne de référence est aussi manquante, on ne peut pas déterminer le groupe
                if (ColumnCleaner.IsMissing(key))
                    continue;

                if (!cache.TryGetValue(key, out var replacement))
                {
                    // Valeurs connues de la colonne A pour les lignes du même groupe
                    var known = _rows
                        .Where(t => Equals(groupProp.GetValue(t), key))
                        .Select(t => target.GetValue(t))
                        .Where(v => !ColumnCleaner.IsMissing(v))
                        .ToList();

                    // Calcul selon le type de remplacement (Mean, Median, Mode)
                    replacement = known.Count > 0
                        ? ComputeReplacement(known, replacementType, target.PropertyType)
                        : null;

                    cache[key] = replacement;
                }

                if (replacement != null)
                    target.SetValue(row, replacement);
            }

            return this._parent;
        }

        private static object ComputeReplacement(List<object> values, ReplacementType type, Type propertyType)
        {
            var targetType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

            switch (type)
            {
                case ReplacementType.Mode:
                    // Fonctionne pour les colonnes numériques et texte
                    var mode = values.GroupBy(v => v)
                                     .OrderByDescending(x => x.Count())
                                     .First().Key;
                    return Convert.ChangeType(mode, targetType, CultureInfo.InvariantCulture);

                case ReplacementType.Mean:
                case ReplacementType.Median:
                    var nums = values
                        .Select(v => Convert.ToDouble(v, CultureInfo.InvariantCulture))
                        .OrderBy(x => x)
                        .ToList();

                    double result;
                    if (type == ReplacementType.Mean)
                        result = nums.Average();
                    else
                    {
                        int n = nums.Count;
                        result = n % 2 == 1 ? nums[n / 2] : (nums[n / 2 - 1] + nums[n / 2]) / 2.0;
                    }

                    // Si la colonne est un int, on arrondit pour pouvoir l'assigner
                    if (targetType == typeof(int) || targetType == typeof(long))
                        result = Math.Round(result);

                    return Convert.ChangeType(result, targetType, CultureInfo.InvariantCulture);

                default:
                    throw new NotSupportedException($"ReplacementType {type} non géré.");
            }
        }


        public void ApplyForwardFill()
        {
            object last = null;

            foreach (var row in _rows)
            {
                var value = Property.GetValue(row);

                if (ColumnCleaner.IsMissing(value))
                {
                    if (last != null)
                        Property.SetValue(row, last);   // on réutilise la dernière valeur connue
                }
                else
                {
                    last = value;                       // on mémorise
                }
            }
        }










        public void ApplyBackwardFill()
        {
            object next = null;

            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                var value = Property.GetValue(_rows[i]);

                if (ColumnCleaner.IsMissing(value))
                {
                    if (next != null)
                        Property.SetValue(_rows[i], next);   // on réutilise la prochaine valeur connue
                }
                else
                {
                    next = value;                            // on mémorise
                }
            }
        }

        public double Covariance( int columnY, bool sample = true)
        {
            var px = this.Property;
            var py = _parent.GetColumn(columnY).Property;

            // On garde uniquement les lignes où les deux valeurs sont présentes
            var pairs = _rows
                .Select(r => (x: px.GetValue(r), y: py.GetValue(r)))
                .Where(t => !ColumnCleaner.IsMissing(t.x) && !ColumnCleaner.IsMissing(t.y))
                .Select(t => (x: Convert.ToDouble(t.x), y: Convert.ToDouble(t.y)))
                .ToList();

            int n = pairs.Count;
            if (n < (sample ? 2 : 1))
                return double.NaN; // pas assez de données

            double meanX = pairs.Average(p => p.x);
            double meanY = pairs.Average(p => p.y);

            double sum = pairs.Sum(p => (p.x - meanX) * (p.y - meanY));

            return sample ? sum / (n - 1) : sum / n;
        }
        private void Apply(object fill)
        {
           
            foreach (var r in _rows)
                if (IsMissing(Property.GetValue(r)))
                    Property.SetValue(r, fill);
        }

        internal static bool IsMissing(object? value) =>
      
    value is null
    || value is DBNull
    || (value is string s && string.IsNullOrWhiteSpace(s))
    || (value is double d && double.IsNaN(d));

        private static bool IsNumeric(Type t) => Type.GetTypeCode(t) is
            TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or
            TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
    }


}
