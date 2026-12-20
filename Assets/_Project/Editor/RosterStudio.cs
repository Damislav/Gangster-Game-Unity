using UnityEngine;
using System.Collections;
using System.IO;
using Rossi.Gameplay;

namespace Rossi.Editor
{
    // Render the actual clothed models in a temporary Play Mode session.
    public static class RosterStudio
    {
        public static void Shoot()
        {
            var city=Object.FindAnyObjectByType<LittleItaly>();
            if(!Application.isPlaying || !city || city.Sim==null)return;
            city.StartCoroutine(Portraits(city));
        }

        static IEnumerator Portraits(LittleItaly city)
        {
            string output="Builds/Portraits";
            Directory.CreateDirectory(output);
            var positions=new Vector3[city.models.Length];
            var rotations=new Quaternion[city.models.Length];
            for(int j=0;j<city.models.Length;j++){positions[j]=city.models[j].position;rotations[j]=city.models[j].rotation;}
            var speed=Time.timeScale;
            var fov=city.lens.fieldOfView;
            city.enabled=false;
            city.panel.enabled=false;
            Time.timeScale=1;
            var stage=new Vector3(0,.1f,-6);
            var lens=city.lens;
            lens.fieldOfView=24;
            var light=new GameObject("Studio bounce");
            Breakwater.Workshop.LightAt(light.transform,stage+new Vector3(.69f,2.1f,1.35f),0xffdcb9,61,3);
            Breakwater.Workshop.LightAt(light.transform,stage+new Vector3(-.72f,2.22f,-.5f),0xffe6cc,86,2);
            foreach(var model in city.models)model.position=Vector3.back*45;
            for(int i=0;i<city.models.Length;i++)
            {
                var m=city.models[i];
                m.SetPositionAndRotation(stage,Quaternion.identity);
                yield return null;
                var head=m.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
                var target=head.position-Vector3.up*.005f;
                lens.transform.position=target+new Vector3(.235f,.067f,1.44f);
                lens.transform.LookAt(target);
                for(int frame=0;frame<6;frame++)yield return null;
                yield return new WaitForEndOfFrame();
                int size=Mathf.Min(Screen.width,Screen.height);
                var image=new Texture2D(size,size,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect((Screen.width-size)/2,(Screen.height-size)/2,size,size),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(output,$"Crew{i:00}.jpg"),image.EncodeToJPG(90));
                Object.Destroy(image);
                m.position=Vector3.back*45;
            }
            Object.Destroy(light);
            for(int j=0;j<city.models.Length;j++)city.models[j].SetPositionAndRotation(positions[j],rotations[j]);
            city.lens.fieldOfView=fov;
            Time.timeScale=speed;
            city.panel.enabled=true;
            city.enabled=true;
            Debug.Log("Roster studio complete");
        }
    }
}
