using Breakwater;
using MafiaSim.Core;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using static UnityEngine.Mathf;

namespace Rossi.Editor
{
    /// <summary>One-time authoring tool. The saved scene is entirely editable and needs no runtime city generator.</summary>
    public sealed partial class CityAuthor
    {
        private const string Base="Assets/_Project/";
        private const string Level=Base+"Scenes/LittleItaly.unity";
        private const string Bundle=Base+"Art/Mulberry.asset";
        private readonly Workshop art=new();
        private int sequence;

        /// <summary>Build the founding district in an empty destination only.</summary>
        [MenuItem("Rossi/Create initial district")]
        public static void Create()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
                throw new System.InvalidOperationException("Save the current scene and exit play mode first.");
            if(System.IO.File.Exists(Level)||System.IO.File.Exists(Bundle))
                throw new System.InvalidOperationException("The city has already been authored. Edit its prefabs directly.");
            foreach(var folder in new[]{"Scenes","Prefabs","Art"})
                if(!AssetDatabase.IsValidFolder(Base+folder))AssetDatabase.CreateFolder("Assets/_Project",folder);
            new CityAuthor().Build();
        }

        private void Build()
        {
            var template=EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            if(!EditorSceneManager.SaveScene(template,Level,true))throw new System.IO.IOException(Level);
            var scene=EditorSceneManager.OpenScene(Level);
            var root=new GameObject("Rossi Dynasty");
            var director=root.AddComponent<LittleItaly>();
            director.sunset=GameObject.Find("Sun").GetComponent<Light>();
            director.lens=GameObject.Find("Main Camera").GetComponent<Camera>();
            director.lens.transform.SetPositionAndRotation(new Vector3(15,42,-39),Quaternion.Euler(49,-26,0));
            var charter=ScriptableObject.CreateInstance<GameConfigSO>();
            AssetDatabase.CreateAsset(charter,Base+"Data/Little Italy.asset");
            AssetDatabase.CreateAsset(new Mesh {name="Mulberry Street mesh library"},Bundle);
            director.charter=charter;
            string[] names={"Vito Rossi","Enzo Russo","Lucia Bellini","Aldo Marino","Nico Ferrara"};
            string[] nicknames={"Vito","Enzo","Lucia","Aldo","Nico"};
            string[] roles={"Capo","Distiller","Bookkeeper","Collector","Enforcer"};
            charter.crew=new CrewProfile[names.Length];
            director.models=new Transform[names.Length];
            director.rings=new GameObject[names.Length];
            int[] cloth={0x56362b,0x293848,0x733738,0x524535,0x323336};
            for(int i=0;i<names.Length;i++)
            {
                charter.crew[i]=new CrewProfile {name=names[i],nickname=nicknames[i],role=roles[i],
                    born=1891+i*3,health=100,loyalty=89,pace=3.45f+i*.17f,
                    traits=i%2==0?"Deliberate":"Quick",abilities=roles[i],portrait=Portrait(i)};
                var person=new Performer(art,null,default,false);
                person.Root.name=names[i];
                var ring=art.Group(person.Root,"Selection");
                for(int s=0;s<32;s++)
                {
                    Vector3 OnCircle(int k)=>new(.59f*Cos(k*PI/16),.026f,.59f*Sin(k*PI/16));
                    ring.Bar(art.Lamp(Gold,7),OnCircle(s),OnCircle(s+1),.064f);
                }
                ring.Finish(false);
                var jacket=person.Root.Find("Balance/Double breasted").GetComponent<MeshRenderer>();
                var materials=jacket.sharedMaterials;
                materials[0]=art.Tile("Tweed",cloth[i]);
                jacket.sharedMaterials=materials;
                director.models[i]=Save(person.Root).transform;
                director.models[i].position=new Vector3(-6.3f,.16f,-11+i);
                director.rings[i]=director.models[i].Find("Selection").gameObject;
                director.rings[i].SetActive(i==0);
            }
            EditorUtility.SetDirty(charter);
            director.fronts=new[]{
                Shop(Site.Compound,"Rossi House","ROSSI",-1,-11,0,0x844a38,3),
                Shop(Site.Distillery,"Distillery","CASKS",1,-11,1,0x644337,2),
                Shop(Site.Grocery,"Grocery","FRUTTA",-1,11,2,0xa56643,4),
                Shop(Site.Speakeasy,"Speakeasy","VELVET",1,11,3,0x713830,3),
                Shop(Site.Restaurant,"Trattoria","ROMA",-1,-30,4,0x8c5346,4),
                Shop(Site.Warehouse,"Freight depot","FREIGHT",1,-30,5,0x766050,1),
                Shop(Site.Precinct,"Precinct","POLICE",-1,30,6,0x858073,2),
                Shop(Site.Hospital,"St. Agnes","ST AGNES",1,30,7,0x95513b,4)
            };
            director.vehicles=new Transform[4];
            for(int i=0;i<4;i++)
            {
                var vehicle=Truck(i);
                director.vehicles[i]=Save(vehicle).transform;
                director.vehicles[i].position=new Vector3(i==2?1.8f:-1.8f,.04f,-32+i*6);
            }
            Save(Avenue());
            var settings=ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode=PanelScaleMode.ScaleWithScreenSize;
            settings.screenMatchMode=PanelScreenMatchMode.Expand;
            settings.referenceResolution=new Vector2Int(1600,900);
            settings.themeStyleSheet=AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Base+"UI/Rossi.tss");
            AssetDatabase.CreateAsset(settings,Base+"UI/CommandPanel.asset");
            var panel=new GameObject("Prohibition HUD").AddComponent<PanelRenderer>();
            var serialized=new SerializedObject(panel);
            serialized.FindProperty("m_PanelSettings").objectReferenceValue=settings;
            serialized.FindProperty("sourceAsset").objectReferenceValue=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base+"UI/Command.uxml");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            director.panel=panel;
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Level,true)};
            AssetDatabase.SaveAssets();
        }

        private GameObject Save(Transform root)
        {
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh=filter.sharedMesh;
                if(!AssetDatabase.Contains(mesh))
                {
                    mesh.name+=" "+sequence++;
                    AssetDatabase.AddObjectToAsset(mesh,Bundle);
                }
                foreach(var material in filter.GetComponent<Renderer>().sharedMaterials)
                    if(!AssetDatabase.Contains(material)) AssetDatabase.AddObjectToAsset(material,Bundle);
            }
            string path=Base+"Prefabs/"+root.name+".prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject,path,InteractionMode.AutomatedAction);
            return root.gameObject;
        }

        // Two-tone, individually cut silhouette cameos. This keeps crew portraits separate from the dev team.
        private Texture2D Portrait(int id)
        {
            var tex=new Texture2D(128,152,TextureFormat.RGBA32,false){name="Cameo "+id};
            int[] suit={0x35231d,0x1e2b30,0x552a25,0x3c3128,0x181b1e};
            for(int y=0;y<152;y++)
            for(int x=0;x<128;x++)
            {
                float u=(x-64)/64f,v=y/152f;
                if(id%2==1)u=-u;
                Color tone=Color.Lerp(Tint(0x614831),Tint(0xe4c693),Clamp01(v+.1f-u*.14f));
                bool Oval(float cx,float cy,float rx,float ry)=>Pow((u-cx)/rx,2)+Pow((v-cy)/ry,2)<1;
                float brim=.75f+u*(id-2)*.037f;
                if(v<.26f-Abs(u)*.113f)tone=Tint(suit[id]);
                if(v>.04f&&v<.35f&&Abs(u)<v*.89f)tone=Tint(Ivory);
                if(v<.26f&&Abs(u)<.045f+v*.083f)tone=Tint(0x42241b);
                if(v>.24f&&v<.5f&&Abs(u)<.243f)tone=Tint(0x603824);
                if(Oval(-.04f,.555f,.41f+id*.008f,.253f)||Oval(.11f,.443f,.298f,.146f))
                {
                    tone=Tint(0x5b3827);
                    if(u>.03f-v*.16f)tone=Tint(0xb27a50);
                    if(v>.622f-u*.11f||v<.434f-u*.15f||u<-.243f)tone=Tint(0x39251d);
                    if(Oval(.169f,.591f,.13f,.019f))tone=Tint(0x211c16);
                    if(Oval(.218f,.578f,.068f,.006f))tone=Tint(Ivory);
                    if(Oval(.265f,.445f,.11f,.013f))tone=Tint(0x361b12);
                }
                if(u>.3f&&u<.51f&&v>.50f&&v<.62f-(u-.3f)*.56f)tone=Tint(0xcb9161);
                if(Oval(-.31f,.52f,.074f,.064f))tone=Tint(0x9e6843);
                if(id==2)
                {
                    if(Oval(-.25f,.686f,.29f,.19f)||Oval(-.42f,.481f,.16f,.19f)||Oval(.12f,.748f,.31f,.089f))tone=Tint(0x291e17);
                }
                else
                {
                    if(Abs(u)<.52f-.5f*(v-brim)&&v>brim&&v<brim+.176f)tone=Tint(0x2a211b);
                    if(Abs(u)<.52f&&v>brim&&v<brim+.057f)tone=Tint(0x100e0b);
                    if(Abs(u)<.83f&&Abs(v-brim)<.025f)tone=Tint(0x201916);
                }
                tone*=.93f+.1f*Repeat(Sin(x*42+y*9)*1213,1);
                tone.a=1;
                tex.SetPixel(x,y,tone);
            }
            tex.Apply();
            AssetDatabase.CreateAsset(tex,Base+"Art/"+tex.name+".asset");
            return tex;
        }

        private Front Shop(Site kind,string name,string sign,int side,float z,int id,int color,int floors)
        {
            var recipe=ScriptableObject.CreateInstance<BuildingArchetypeSO>();
            recipe.kind=kind;recipe.businessName=name;
            switch(kind)
            {
                case Site.Warehouse:recipe.capacity=60;recipe.units=14;recipe.produces=Goods.Provisions;break;
                case Site.Distillery:recipe.consumes=Goods.Grain;recipe.produces=Goods.Liquor;recipe.units=3;recipe.revenue=40;recipe.suspicion=5;break;
                case Site.Speakeasy:recipe.consumes=Goods.Liquor;recipe.revenue=145;recipe.suspicion=10;break;
                case Site.Restaurant:recipe.consumes=Goods.Provisions;recipe.revenue=103;recipe.washLimit=74;break;
                case Site.Grocery:recipe.consumes=Goods.Provisions;recipe.revenue=88;recipe.washLimit=60;break;
            }
            AssetDatabase.CreateAsset(recipe,Base+"Data/"+name+".asset");
            var b=art.Group(null,name);
            var front=b.root.gameObject.AddComponent<Front>();
            front.recipe=recipe;
            front.door=Node("Entrance",b.root,new(0,0,-1.62f));
            var wall=art.Tile("Brick",color);
            b.Box(art.Tile("Timber",0x986344),new(0,.067f,5.5f),new(15,.134f,11),true);
            b.Box(wall,new(0,2,10.8f),new(15,4,.4f),true);
            for(int s=-1;s<=1;s+=2)
            {
                b.Box(wall,new(7.37f*s,2,5.5f),new(.26f,4,11),true);
                b.Box(wall,new(4.35f*s,.48f,0),new(6.31f,.93f,.3f),true);
                b.Box(art.Iron,new(s*1.14f,1.67f,0),new(.27f,3.32f,.45f));
                for(int j=1;j<=6;j++)b.Box(art.Iron,new(s*(j+1.14f),1.9f,0),new(.076f,2.1f,.26f));
                b.Box(art.Brass,new(s*4.29f,2.47f,-.05f),new(6.24f,.064f,.25f));
                for(int j=0;j<3;j++)
                {
                    Vector3 point=new(s*4.95f,.17f,2.17f+j*3.1f);
                    if(id==1||id==5)
                    {
                        b.Tube(art.Tile("Timber",0x93542c),point,point+Vector3.up*1.45f,.68f,20);
                        for(int band=0;band<3;band++)b.Tube(art.Iron,point+Vector3.up*(.1f+band*.6f),point+Vector3.up*(.18f+band*.6f),.697f);
                        if(id==1)b.Tube(art.Brass,point+Vector3.up*1.45f,point+Vector3.up*2.35f,.174f);
                    }
                    else
                    {
                        b.Box(art.Tile("Timber",0x784c32),point+Vector3.up*.39f,new(2.4f,.78f,1.54f));
                        b.Box(art.Paint(id==7?0xc0c8b9:0x9c5e46),point+Vector3.up*.83f,new(2.49f,.12f,1.59f));
                        b.Round(art.Lamp(Ivory,6),point+Vector3.up*1.14f,new(.26f,.49f,.26f));
                    }
                }
                LightAt(b.root,new(s*3,3.31f,4.4f),id==7?Mist:Gold,179,8);
            }
            b.Box(art.Iron,new(0,3.5f,-.12f),new(15,1.17f,.54f));
            b.Box(art.Brass,new(0,2.97f,-.428f),new(15,.085f,.05f));
            District.Sign(b,sign,new(0,3.5f,-.46f),.765f,art.Lamp(id==3?Red:Ivory,12));
            LightAt(b.root,new(0,2.66f,-1.41f),id==3?Red:0xffae5f,220,7);
            b.Box(art.Tile("Timber",0x805034),new(0,.71f,7.44f),new(5.1f,1.2f,.97f));
            b.Box(art.Brass,new(0,1.31f,7.44f),new(5.2f,.1f,1.1f));
            b.Finish();
            var highlight=art.Group(b.root,"Marked frontage");
            highlight.Box(art.Lamp(Gold,7),new(0,.171f,-.45f),new(14.86f,.04f,.14f));
            highlight.Finish(false);
            front.highlight=highlight.root.gameObject;
            front.highlight.SetActive(false);
            front.roof=Upper(b.root,id,floors,wall);
            front.sign=Node("Map anchor",b.root,new(0,4.4f+3.4f*floors,2));
            Save(b.root);
            b.root.SetPositionAndRotation(new(side*8.15f,0,z),Quaternion.Euler(0,side*90,0));
            return front;
        }
    }
}
