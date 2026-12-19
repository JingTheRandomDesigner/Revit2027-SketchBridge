using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using B=Autodesk.Revit.DB.BuiltInParameter;

namespace SketchBridge;
internal sealed class Model {
    string? testWallUid;
    static double Ft(double mm)=>mm/304.8;
    static double Mm(double ft)=>Math.Round(ft*304.8,2);
    static XYZ Point(double x,double y,double z)=>new(Ft(x),Ft(y),Ft(z));
    static IEnumerable<T> All<T>(Document d) where T:Element =>
        new FilteredElementCollector(d).OfClass(typeof(T)).Cast<T>();
    static Level At(Document d,double z) =>
        All<Level>(d).FirstOrDefault(l=>Math.Abs(l.ProjectElevation-Ft(z))<1e-6)??Level.Create(d,Ft(z));
    static object Inspect(Document d) {
        var walls=All<Wall>(d).ToList();
        return new {
            project=d.Title,
            levels=All<Level>(d).OrderBy(l=>l.ProjectElevation).Select(l=>new {name=l.Name,elevation_mm=Mm(l.ProjectElevation)}).ToArray(),
            walls=walls.Count,slabs=All<Floor>(d).Count(),openings=All<Opening>(d).Count(),
            architectural_columns=new FilteredElementCollector(d).OfCategory(BuiltInCategory.OST_Columns).WhereElementIsNotElementType().GetElementCount(),
            wall_sample=walls.Take(25).Select(w=>new {id=w.Id.Value,type=w.Name,thickness_mm=Mm(w.Width),
                 length_mm=w.Location is LocationCurve lc ? Mm(lc.Curve.Length):(double?)null,
                 height_mm=w.get_Parameter(B.WALL_USER_HEIGHT_PARAM) is Parameter h ? Mm(h.AsDouble()):(double?)null}).ToArray()
        };
    }
    public object Run(Document d,string tool,Dictionary<string,int> a,long deadline) {
        if(tool=="inspect_model") return Inspect(d);
        if(d.IsReadOnly || d.IsModifiable) throw new Exception("Finish the current command and use a writable project.");
        bool edit=tool=="set_test_height";
        bool shell=tool=="create_sketch_shell";
        if(!edit && (All<Wall>(d).Any() || All<Floor>(d).Any()))
            throw new Exception("There are walls or floors here. Use an empty test project. No changes made.");
        Wall? existing=null;
        WallType? wt=null;
        string summary;
        if(edit) {
            existing=testWallUid==null?null:d.GetElement(testWallUid) as Wall;
            if(existing==null || existing.Id.Value!=a["wall_id"] || All<Wall>(d).Count()!=1)
                throw new Exception("Only the single test wall made during this activation can be adjusted.");
            summary=$"Set test wall {existing.Id.Value} to {a["height_mm"]} mm high.";
        } else {
            int thickness=shell?200:a["target_thickness_mm"];
            wt=All<WallType>(d).Where(t=>t.Kind==WallKind.Basic && t.Width>=Ft(80) && t.Width<=Ft(shell?350:400))
                .OrderBy(t=>Math.Abs(t.Width-Ft(thickness))).FirstOrDefault()??throw new Exception("No compatible Basic Wall. Use an architectural template.");
            summary=(shell?
                $"Add 4 volumes, 16 walls, 7 floor slabs, 9 opening cuts and up to 6 columns. West width {a["west_width_mm"]} mm, projection {a["projection_mm"]} mm.":
                $"Create one wall along X from (0,0,0). Length {a["length_mm"]} mm, height {a["height_mm"]} mm.")
                +$"\nWall type: {wt.Name} ({Mm(wt.Width)} mm). Missing levels will be added.";
        }
        if(TaskDialog.Show("Sketch Bridge | Confirm model change",$"{d.Title}\n{summary}\nProceed?",
              TaskDialogCommonButtons.Yes|TaskDialogCommonButtons.No,TaskDialogResult.No)!=TaskDialogResult.Yes)
            throw new Exception("Declined. No changes made.");
        if(Environment.TickCount64>deadline) throw new Exception("Request expired. No changes made.");
        using var tx=new Transaction(d,"Sketch Bridge - "+tool);
        if(tx.Start()!=TransactionStatus.Started) throw new Exception("Cannot start a transaction.");
        string? uid=null;
        string detail="Done";
        try {
            if(edit) {
                var h=existing!.get_Parameter(B.WALL_USER_HEIGHT_PARAM);
                if(h==null || h.IsReadOnly) throw new Exception("Test wall height is constrained.");
                h.Set(Ft(a["height_mm"]));
                if(Math.Abs(Mm(h.AsDouble())-a["height_mm"])>.01) throw new Exception("Unexpected wall height.");
            } else if(shell) {
                detail=BuildShell(d,wt!,a["west_width_mm"],a["projection_mm"]);
            } else {
                var w=Wall.Create(d,Line.CreateBound(XYZ.Zero,Point(a["length_mm"],0,0)),wt!.Id,At(d,0).Id,Ft(a["height_mm"]),0,false,false);
                uid=w.UniqueId;
            }
            d.Regenerate();
            if(tx.Commit()!=TransactionStatus.Committed) throw new Exception("Commit not confirmed. Check Revit and inspect before retrying.");
        } catch {if(tx.GetStatus()==TransactionStatus.Started) tx.RollBack(); throw;}
        if(uid!=null) testWallUid=uid;
        return new {committed=true,detail,readback=Inspect(d)};
    }
    record Cut(bool Left,int Start,int Sill,int Width,int Height);
    record Box(int X,int Y,int R,int Back,int Base,int Top,bool Cap,Cut[] Cuts);
    static string BuildShell(Document d,WallType wt,int width,int projection) {
        int x=width+50;
        Box[] boxes=[
            new(0,1500,width,7500,2400,6600,true, [new(true,1300,1200,3050,2350),new(false,540,340,1260,1100),new(false,4000,1250,600,2200)]),
            new(x,1500-projection,x+4500,6000,3600,9600,true,[new(false,470,2450,2560,2850),new(false,520,500,630,680),new(false,3210,440,760,1310),new(true,370,2510,880,2750)]),
            new(x,1500,x+4500,6000,0,3600,false,[new(false,500,20,3500,2950)]),
            new(x+4550,1500,x+8000,7500,0,4800,true,[new(false,960,20,1650,3090)])
        ];
        var ft=All<FloorType>(d).Where(t=>!t.IsFoundationSlab)
           .Select(t=>(type:t,depth:t.GetCompoundStructure()?.GetWidth()??0))
           .Where(t=>t.depth>=Ft(70)&&t.depth<=Ft(350)).OrderBy(t=>Math.Abs(t.depth-Ft(200))).FirstOrDefault();
        if(ft.type==null) throw new Exception("Need a non-foundation floor type 70 to 350 mm thick.");
        var levels=boxes.SelectMany(b=>new[]{b.Base,b.Top}).Distinct().ToDictionary(z=>z,z=>At(d,z));
        double half=wt.Width*152.4;
        var cuts=new List<(Wall,XYZ,XYZ)>();
        foreach(var b in boxes) {
            XYZ[] Corners(int z,double offset) => [Point(b.X+offset,b.Y+offset,z), Point(b.R-offset,b.Y+offset,z),
                Point(b.R-offset,b.Back-offset,z),Point(b.X+offset,b.Back-offset,z)];
            void Slab(int z) {
                var p=Corners(z,0);
                var loop=new CurveLoop();
                for(int i=0;i<4;i++) loop.Append(Line.CreateBound(p[i],p[(i+1)%4]));
                var f=Floor.Create(d,new List<CurveLoop>{loop},ft.type.Id,levels[z].Id);
                f.get_Parameter(B.FLOOR_HEIGHTABOVELEVEL_PARAM).Set(0.0);
            }
            Slab(b.Base);
            if(b.Cap) Slab(b.Top);
            var p=Corners(b.Base,half);
            var faces=new Wall[4];
            for(int i=0;i<4;i++) faces[i]=Wall.Create(d,Line.CreateBound(p[i],p[(i+1)%4]),wt.Id,levels[b.Base].Id,Ft(b.Top-b.Base)-ft.depth,0,false,false);
            foreach(var c in b.Cuts) {
                XYZ P(int u,int v)=>c.Left?Point(b.X+half,b.Y+u,b.Base+v):Point(b.X+u,b.Y+half,b.Base+v);
                cuts.Add((faces[c.Left?3:0],P(c.Start,c.Sill),P(c.Start+c.Width,c.Sill+c.Height)));
            }
        }
        d.Regenerate();
        foreach(var (wall,p,q) in cuts) d.Create.NewOpening(wall,p,q);
        d.Regenerate();
        var info=Columns(d,width,ft.depth,levels);
        if(All<Wall>(d).Count()!=16 || All<Floor>(d).Count()!=7) throw new Exception("Unexpected element count. Rolling back.");
        return $"Cap slabs use {ft.type.Name}. All openings are unglazed. "+info;
    }
    static string Columns(Document d,int width,double depth,Dictionary<int,Level> levels) {
        var sym=new FilteredElementCollector(d).OfCategory(BuiltInCategory.OST_Columns).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
           .OrderBy(t=>t.Id.Value).FirstOrDefault();
        if(sym==null) return "No architectural column family loaded. No columns added.";
        using var sub=new SubTransaction(d);
        sub.Start();
        try {
            if(!sym.IsActive) {sym.Activate();d.Regenerate();}
            foreach(double x in new[]{500.0,width/2.0,width-500.0})
            foreach(double y in new[]{2000.0,7000.0}) {
                var col=d.Create.NewFamilyInstance(Point(x,y,0),sym,levels[0],StructuralType.NonStructural);
                col.get_Parameter(B.FAMILY_TOP_LEVEL_PARAM).Set(levels[2400].Id);
                col.get_Parameter(B.FAMILY_BASE_LEVEL_OFFSET_PARAM).Set(0.0);
                col.get_Parameter(B.FAMILY_TOP_LEVEL_OFFSET_PARAM).Set(-depth);
            }
            return sub.Commit()==TransactionStatus.Committed?$"Check column size: {sym.FamilyName} {sym.Name}.":"Columns skipped.";
        } catch(Exception ex) {
            if(sub.GetStatus()==TransactionStatus.Started) sub.RollBack();
            return "Columns skipped. "+ex.Message;
        }
    }
}
