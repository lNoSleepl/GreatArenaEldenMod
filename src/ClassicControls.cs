using SoulsFormats;

partial class Program
{
    // The game initializes new PC profiles from Type A. Use the original
    // classic Type B bindings, including the corresponding menu shortcuts.
    static readonly string[] pcBindings={"keyboardKeyId","keyboardModifyKey","mouseKeyId","mouseModifyKey"};
    static void ClassicControls()
    {
        var classic=Table("KeyAssignParam_TypeB",reg).Rows.ToDictionary(r=>r.ID);
        foreach(var row in Tab("KeyAssignParam_TypeA").Rows)
            foreach(string key in pcBindings)
                row[key].Value=classic[row.ID][key].Value;
    }

    static void CheckControls(BND4 archive)
    {
        var a=Table("KeyAssignParam_TypeA",archive).Rows.ToDictionary(r=>r.ID);
        var b=Table("KeyAssignParam_TypeB",archive).Rows;
        Check(a.Count==54 && b.Count==a.Count && b.All(row=>pcBindings.All(key=>
            Equals(a[row.ID][key].Value,row[key].Value))),"Classic keyboard/mouse bindings");
        Check(Convert.ToInt32(a[6]["keyboardKeyId"].Value)==126 &&
              Convert.ToInt32(a[7]["keyboardKeyId"].Value)==102 &&
              Convert.ToInt32(a[20]["keyboardKeyId"].Value)==-1,"Space roll / F jump / no F skill conflict");
    }
}
