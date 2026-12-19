using UnityEngine;
using static UnityEngine.Mathf;
using static Breakwater.Workshop;

namespace Breakwater
{
    internal sealed class Soundstage
    {
        public enum Cue { Fire, Explosion, Rain, Step, Engine, Brass, Reload, Deal, Thunder, Skid }
        readonly AudioClip[] clips=new AudioClip[10];
        readonly AudioSource[] emitters=new AudioSource[15];
        readonly AudioSource bed,score,engine,skid;
        int cursor;
        public float Music=.58f,Volume=.8f;
        readonly System.Random random=new System.Random(313);
        const int Rate=32000;
        const float Tau=2*PI;
        public Soundstage(Workshop art,Transform parent,Transform motor)
        {
            AudioSource Source(Transform at,Cue cue,bool loop)
            {
                var source=Node(cue.ToString(),at,default).gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.loop=loop;
                source.volume=0;
                source.minDistance=5;
                source.maxDistance=80;
                source.dopplerLevel=.17f;
                source.spatialBlend=!loop||at==motor?.91f:0;
                if(loop){source.clip=clips[(int)cue];source.Play();}
                return source;
            }
            float[] length={1.31f,3.8f,6,.26f,2,16,.72f,.88f,5,2};
            for(int i=0;i<clips.Length;i++)
            {
                var cue=(Cue)i;
                var wave=new float[(int)(Rate*length[i])];
                Synthesize(cue,wave);
                clips[i]=art.Keep(AudioClip.Create(cue.ToString(),wave.Length,1,Rate,false));
                clips[i].SetData(wave,0);
            }
            for(int i=0;i<emitters.Length;i++)emitters[i]=Source(parent,Cue.Fire,false);
            bed=Source(parent,Cue.Rain,true);
            score=Source(parent,Cue.Brass,true);
            engine=Source(motor,Cue.Engine,true);
            skid=Source(motor,Cue.Skid,true);
        }
        void Synthesize(Cue cue,float[] wave)
        {
            float low=0,mid=0;
            int[] bass={38,45,41,36,34,41,37,33,31,38,34,35,33,40,43,37};
            int[] lead={65,69,72,76,69,67,65,64,62,65,69,72,67,65,64,60,58,62,65,69,62,60,58,57,61,64,67,70,69,67,64,61};
            float Hz(int n)=>440*Pow(2,(n-69)/12f);
            for(int i=0;i<wave.Length;i++)
            {
                float t=i/(float)Rate;
                float n=(float)random.NextDouble()*2-1;
                low+=(n-low)*.024f;
                mid+=(n-mid)*.23f;
                float v=0;
                switch(cue)
                {
                    case Cue.Rain:
                        v=low*.62f+mid*.17f+n*.029f+Sin(Tau*49*t)*.009f;
                        break;
                    case Cue.Engine:
                        float p=Tau*37*t;
                        v=(Sin(p)+Sin(p*2)*.69f+Sin(p*4+.4f*Sin(p))*.34f+Sin(p*7)*.18f)*.16f+low*.53f;
                        break;
                    case Cue.Brass:
                        float beat=t%1, off=t%.5f;
                        float hz=Hz(lead[(int)(t*2)%32]);
                        float q=Tau*hz*off+Sin(Tau*4*off)*.11f;
                        float leadVoice=Sin(q+.29f*Sin(q))+.18f*Sin(2*q);
                        v=Sin(Tau*Hz(bass[(int)t%16])*beat)*Exp(-beat*4)*.43f;
                        v+=leadVoice*Exp(-off*6)*Min(1,off*57)*.138f;
                        v+=Sin(Tau*hz*.5f*off)*Exp(-off*7)*.09f;
                        v+=n*Exp(-off*37)*.048f;
                        break;
                    case Cue.Fire:
                        v=n*Exp(-t*82)+mid*Exp(-t*15)*1.76f+Sin(Tau*(134-295*t)*t)*Exp(-t*25);
                        v+=low*(.67f+.48f*Sin(t*82))*Exp(-t*3);
                        break;
                    case Cue.Explosion:
                    case Cue.Thunder:
                        v=(low*3.4f+mid*.59f+Sin(Tau*(52-4*t)*t)*.24f)*Exp(-t*1.39f)
                            +(cue==Cue.Explosion?n*Exp(-t*12):low*Sin(13*t)*Exp(-.64f*t));
                        break;
                    case Cue.Step:
                        v=(mid+Sin(Tau*89*t)*.68f)*Exp(-t*31)+n*.18f*Exp(-t*9);
                        break;
                    case Cue.Reload:
                        v=(n*.73f+.26f*Sin(Tau*1630*t))*Exp(-Abs(t-.14f)*98)
                            +(mid*1.34f+Sin(Tau*431*t)*.6f)*Exp(-Abs(t-.53f)*57);
                        break;
                    case Cue.Skid:v=n*.17f+mid*.36f+.13f*Sin(Tau*739*t+Sin(22*t)*6);break;
                    default:v=(Sin(Tau*587*t)+.64f*Sin(Tau*880*t))*.31f*Exp(-t*5);break;
                }
                wave[i]=Clamp(v,-1,1)*Min(1,(wave.Length-i)*.005f);
            }
        }
        public void Play(Cue cue,Vector3 position,float volume=1)
        {
            var a=emitters[cursor++%emitters.Length];
            a.transform.position=position;
            a.volume=volume*Volume;
            a.pitch=UnityEngine.Random.Range(.94f,1.07f);
            a.clip=clips[(int)cue];
            a.Play();
        }
        public void DistrictMix(bool ledger,float dt)
        {
            float fade=1-Exp(-dt*5);
            bed.volume=Lerp(bed.volume,(ledger?.08f:.34f)*Volume,fade);
            score.volume=Lerp(score.volume,(ledger?.43f:.21f)*Music,fade);
        }
        public void Mix(bool indoor,Motorcar car,bool menu,float dt)
        {
            float fade=1-Exp(-dt*5);
            bed.volume=Lerp(bed.volume,(indoor?.13f:.49f)*Volume,fade);
            score.volume=Lerp(score.volume,(menu?.58f:indoor?.64f:.145f)*Music,fade);
            float speed=Abs(car.Speed);
            engine.volume=Lerp(engine.volume,car.Driven?Volume*.61f:.083f*Volume,fade);
            engine.pitch=Lerp(engine.pitch,.84f+speed*.077f+Repeat(speed,8)*.094f,fade);
            skid.volume=Lerp(skid.volume,car.Driven&&car.Sliding&&speed>3?Volume*.52f:0,fade);
        }
    }
}
