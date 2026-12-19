using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Unity.Cinemachine;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using Random=UnityEngine.Random;

namespace Breakwater
{
    internal sealed class Atmosphere
    {
        readonly Light moon;
        float moonPower;
        readonly VolumeProfile profile;
        float nextFlash=14,storm;
        public Atmosphere(Workshop art,Transform parent,Light sun,Camera camera)
        {
            moon=sun;
            sun.transform.rotation=Quaternion.Euler(42,-36,0);
            sun.useColorTemperature=false;
            sun.color=Tint(0x9acaee);
            sun.intensity=moonPower=5.1f;
            sun.shadows=LightShadows.Soft;
            var volume=Node("Blue hour",parent,default).gameObject.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=100;
            var p=art.Keep(ScriptableObject.CreateInstance<VolumeProfile>());
            profile=p;
            volume.sharedProfile=p;
            T Add<T>() where T:VolumeComponent => art.Keep(p.Add<T>(false));
            var env=Add<VisualEnvironment>();
            env.skyType.Override((int)SkyType.Gradient);
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky=Add<GradientSky>();
            sky.top.Override(Tint(0x172b43).linear);
            sky.middle.Override(Tint(0x64879a).linear);
            sky.bottom.Override(Tint(0x28313c).linear);
            sky.gradientDiffusion.Override(2.35f);
            sky.exposure.Override(2.07f);
            var fog=Add<Fog>();
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(94);
            fog.baseHeight.Override(2);
            fog.maximumHeight.Override(38);
            fog.depthExtent.Override(91);
            fog.albedo.Override(Tint(0x9cb6c5));
            fog.anisotropy.Override(.22f);
            var ao=Add<ScreenSpaceAmbientOcclusion>();
            ao.intensity.Override(1.28f);
            ao.radius.Override(.72f);
            ao.directLightingStrength.Override(.46f);
            Add<ScreenSpaceReflection>().enabled.Override(true);
            var exposure=Add<Exposure>();
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(1.11f);
            var bloom=Add<Bloom>();
            bloom.intensity.Override(.29f);
            bloom.threshold.Override(.91f);
            Add<Vignette>().intensity.Override(.228f);
            Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var grade=Add<ColorAdjustments>();
            grade.saturation.Override(-7);
            grade.contrast.Override(4);
            Add<FilmGrain>().intensity.Override(.18f);
            var hd=camera.GetComponent<HDAdditionalCameraData>();
            hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        }
        public void Dusk()
        {
            moonPower=15;
            moon.intensity=moonPower;
            moon.color=Tint(0xffdaae);
            moon.transform.rotation=Quaternion.Euler(47,-50,0);
            if(profile.TryGet<GradientSky>(out var sky))sky.exposure.value=3.8f;
            if(profile.TryGet<Exposure>(out var exposure))exposure.fixedExposure.value=1.28f;
            if(profile.TryGet<Fog>(out var fog))fog.meanFreePath.value=173;
        }
        public bool Weather(float dt)
        {
            nextFlash-=dt;
            if(nextFlash<=0) { nextFlash=Random.Range(19f,44); storm=.46f; }
            bool thunder=storm>0&&storm<=dt;
            storm=Max(0,storm-dt);
            moon.intensity=moonPower+(storm>.37f||storm>.19f&&storm<.255f?22:0);
            return thunder;
        }
    }

    internal sealed class ChaseCamera
    {
        readonly Transform pivot;
        readonly CinemachineCamera shot;
        readonly CinemachineThirdPersonFollow follow;
        readonly CinemachineImpulseSource impulse;
        public float Yaw=-23,Pitch=5;
        public readonly Camera Lens;
        public Vector3 Forward=>Quaternion.Euler(0,Yaw,0)*Vector3.forward;

        public ChaseCamera(Transform parent,Camera lens)
        {
            Lens=lens;
            lens.gameObject.AddComponent<CinemachineBrain>();
            pivot=Node("Aim",parent,default);
            var rig=Node("Shoulder",parent,default);
            shot=rig.gameObject.AddComponent<CinemachineCamera>();
            shot.Follow=pivot;
            shot.Lens.NearClipPlane=.045f;
            shot.Lens.FarClipPlane=395;
            shot.Lens.FieldOfView=54;
            follow=rig.gameObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.Damping=new Vector3(.075f,.125f,.066f);
            follow.AvoidObstacles.Enabled=true;
            follow.AvoidObstacles.CollisionFilter=1;
            follow.AvoidObstacles.CameraRadius=.165f;
            follow.AvoidObstacles.DampingFromCollision=.32f;
            follow.VerticalArmLength=0;
            follow.CameraDistance=3.12f;
            follow.ShoulderOffset=new(.52f,0,0);
            follow.CameraSide=1;
            rig.gameObject.AddComponent<CinemachineImpulseListener>();
            impulse=rig.gameObject.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseType=CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            impulse.ImpulseDefinition.ImpulseShape=CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulse.ImpulseDefinition.ImpulseDuration=.18f;
        }
        public void Kick(float force)=>impulse.GenerateImpulseWithVelocity(new Vector3(Random.Range(-.45f,.45f),1,.25f)*force);
        public void Track(Transform subject,bool car,bool aim,float speed,float dt,bool title)
        {
            float t=1-Exp(-dt*10);
            float run=Clamp01(Abs(speed)/(car?21:6));
            pivot.position=subject.position+Vector3.up*(car?1.57f:aim?1.506f:1.393f);
            pivot.rotation=Quaternion.Euler(Pitch,Yaw,0);
            follow.CameraDistance=Lerp(follow.CameraDistance,title?4.1f:car?6.48f+run:aim?1.62f:3.48f,t);
            follow.ShoulderOffset=Vector3.Lerp(follow.ShoulderOffset,new Vector3(title?-1.26f:car?0:aim?.43f:.545f,car?.32f:.065f,0),t);
            shot.Lens.FieldOfView=Lerp(shot.Lens.FieldOfView,aim?40:car?61+run*6:53+run*4,t);
        }
    }
}
