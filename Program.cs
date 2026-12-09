using Auto_Cleaner;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;

string path = @"C:\Users\troum\source\repos\Auto-Cleaner\Data.csv";
//string first = File.ReadLines(path).First();
////Console.WriteLine(first);



//IReadOnlyList<Type> types = new List<Type>()
//{
//   typeof (int?)  ,
//     typeof (int)  ,
//     typeof (int)   ,
//      typeof (int) , 
//      typeof (string) ,
//};


//var type = CsvClassBuilder.BuildType(path, types);

//object row = Activator.CreateInstance(type)!;

//List<object> rows = CsvClassBuilder.Load(path, type); 

//foreach(dynamic r in rows)
//{
//    Console.WriteLine(r.e);

//}


//var propB = type.GetProperty("b")!; 
//var secondeValeur = rows.Select(r => (int)propB.GetValue(r)!).ToList();


//var propA = type.GetProperty("a")!;

//List<int?> valeurs = rows.Select(t => (int?)propA.GetValue(t)!).ToList();
//Console.WriteLine(valeurs.Max());


//int nullValues = valeurs.Count(r => !r.HasValue);
//Console.WriteLine($"The Null Value : {nullValues}");



//IndependantCleaner cl = new IndependantCleaner(rows, type);
//cl.GetColumn(0).ReplaceWith(ReplacementType.Max); 





//string path = Path.Combine(Path.GetTempPath(), "Data.csv");

//1.Creer le fichier de test
//File.WriteAllText(path,
//@"a,b,c,d,e
//1,2,3,4,3.4
//,2,3,4,3.4
//3,2,3,4,3.4
//,2,3,4,3.4
//");

// 2. Types : les colonnes avec des vides doivent etre nullables
var types = new List<Type>
{
    typeof(double?), // age_client
    typeof(double?), // revenu_annuel
    //typeof(double?), // montant_transaction
    //typeof(double?), // temps_traitement_min
    //typeof(double?), // poids_colis_kg
    //typeof(double?), // distance_livraison_km
    //typeof(double?), // score_satisfaction
    //typeof(string),  // segment_client
    typeof(string)   // type_envoi
};

Type type = CsvClassBuilder.BuildType(path, types);
List<object> rows = CsvClassBuilder.Load(path, type);

//// 3. Avant nettoyage
//var propA = type.GetProperty("a")!;
//Console.WriteLine("Nulls avant : " + rows.Count(r => propA.GetValue(r) == null));   // attendu : 2
//Console.WriteLine("Colonne a avant : " + string.Join(", ", rows.Select(r => propA.GetValue(r) ?? "null")));

//// 4. Nettoyage
//var cleaner = new IndependantCleaner(rows, type, path);
//cleaner.GetColumn(0).ReplaceNullValueWith(ReplacementType.Zero);

//// 5. Apres nettoyage
//Console.WriteLine("Nulls apres : " + rows.Count(r => propA.GetValue(r) == null));    // attendu : 0
//Console.WriteLine("Colonne a apres : " + string.Join(", ", rows.Select(r => propA.GetValue(r))));

//// 6. Sauvegarde dans un autre fichier et relecture
//string outPath = Path.Combine(Path.GetTempPath(), "test_cleaner_clean.csv");
//cleaner.Save(outPath);
//Console.WriteLine("\nContenu du fichier sauvegarde :");
//Console.WriteLine(File.ReadAllText(outPath));


// Je Veus Calculer La covariance Entre Deux Column 


IndependantCleaner independantCleaner = new IndependantCleaner(rows, type, path);


//var AgeProp = type.GetProperty("age_client");
//var RevenueProp = type.GetProperty("revenu_annuel");

//Console.WriteLine("Nulls apres : " + rows.Count(r => RevenueProp.GetValue(r) == null));


//var RevenueClumn = independantCleaner.GetColumn(1);
// RevenueClumn.ReplaceNullValueWithBasedOn(2,ReplacementType.Mean).Save();


//Console.WriteLine("Nulls After Cleaning  : " + rows.Count(r => RevenueProp.GetValue(r) == null));


//Console.WriteLine("================================================");
//Console.WriteLine("Calculating The Norme Of Each Row");
for(int i = 0;  i < 5; i++ )
{
    Console.WriteLine($"The Norme Of The  {i+1} eme Row is : {independantCleaner.CalculateNorme(i)}");
}














