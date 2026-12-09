using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Auto_Cleaner
{
    public class Utils
    {
        //public double Covariance(int columnX, int columnY, bool sample = true)
        //{
            
        //    var px = GetColumn(columnX).Property;
        //    var py = GetColumn(columnY).Property;

        //    // On garde uniquement les lignes où les deux valeurs sont présentes
        //    var pairs = _rows
        //        .Select(r => (x: px.GetValue(r), y: py.GetValue(r)))
        //        .Where(t => !ColumnCleaner.IsMissing(t.x) && !ColumnCleaner.IsMissing(t.y))
        //        .Select(t => (x: Convert.ToDouble(t.x), y: Convert.ToDouble(t.y)))
        //        .ToList();

        //    int n = pairs.Count;
        //    if (n < (sample ? 2 : 1))
        //        return double.NaN; // pas assez de données

        //    double meanX = pairs.Average(p => p.x);
        //    double meanY = pairs.Average(p => p.y);

        //    double sum = pairs.Sum(p => (p.x - meanX) * (p.y - meanY));

        //    return sample ? sum / (n - 1) : sum / n;
        //}
    }
}
