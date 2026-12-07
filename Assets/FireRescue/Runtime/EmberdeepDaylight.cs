using System;
using UnityEngine;

namespace FireRescue
{
    // LoopSpec §8.1: puts a time of day (EmberdeepTimeOfDay) on a scene: the scene's sun (a directional light under the board
    // or camp set, so its azimuth is board-relative wherever the board was placed), the Unity ambient, the sky window
    // (EmberdeepImmersiveSky on the same object, found when it exists) and the board grade global _EmberdeepDayGrade.
    // - Fireground: follows the run's stage; the first stage it sees snaps, a later one (the next level) eases over
    //   EaseSeconds. It records the stage for the camp (EmberdeepTimeOfDay.LastPlayedStage).
    // - Camp: shows the last-played stage's time, morning when none.
    // - Night (the finale, EmberdeepCampFinaleView): 0..1; the grade fades out and the lamp eases back to the old evening
    //   lamp, so full night is the approved night look and its dusk is the last level's.
    // The lamp: EmberdeepOutcomeView flares and dims it at a level's end and restores what it captured; while it holds the
    // lamp (holdLamp) this leaves it alone, and it runs after the outcome view so a restore that lands on a new stage is
    // overwritten in the same frame.
    // Globals go back to 0 on disable/destroy and at subsystem registration (EmberdeepTimeOfDay.ResetSession).
    [DefaultExecutionOrder(10030)]
    public sealed class EmberdeepDaylight : MonoBehaviour
    {
        public const float EaseSeconds=3f;
        public Light Lamp {get;private set;}
        public EmberdeepImmersiveSky Sky {get;set;}
        // The stage shown (-1: none, the first level's morning) and the look on screen this frame.
        public int Stage {get;private set;}=int.MinValue;
        public EmberdeepTimeOfDay.Look Current {get;private set;}=EmberdeepTimeOfDay.Keys[0];
        public EmberdeepTimeOfDay.Look Target {get;private set;}=EmberdeepTimeOfDay.Keys[0];
        public bool Easing=>blend<1;
        public float Night {get;set;}
        public Vector4 AppliedGrade {get;private set;}

        Func<int> stageSource;Func<bool> holdLamp;Func<EmberdeepLevel> levelSource;float shownHour=float.NaN;
        bool driveAmbient,recordPlayed,seen,lampDirty=true;
        EmberdeepTimeOfDay.Look from;float blend=1,appliedNight=-1;

        // lamp: the scene's directional light, parented under the board's frame. stage: the fireground's run stage (null:
        // a fixed stage set by Show). holdLamp: true while something else animates the lamp (the outcome moment). level: the
        // level being played (FireRun.StageLevel), whose own hour is shown (EmberdeepTimeOfDay.HourOf): the level gym's
        // Play this level plays a level that is not the campaign's at that stage (2026-12-05), and a RESTART after the gym
        // changed its hour eases to the new one.
        public void Bind(Light lamp,bool ambient,Func<int> stage=null,Func<bool> hold=null,bool record=false,Func<EmberdeepLevel> level=null)
        {
            Lamp=lamp;driveAmbient=ambient;stageSource=stage;holdLamp=hold;recordPlayed=record;levelSource=level;lampDirty=true;
            if(stageSource!=null){Show(stageSource(),true);seen=false;}
        }
        public void Show(int stage,bool snap)
        {
            stage=Mathf.Max(-1,stage);float hour=HourAt(stage);
            if(stage==Stage && !snap && hour==shownHour)return;
            Stage=stage;shownHour=hour;Target=EmberdeepTimeOfDay.At(hour);
            if(recordPlayed)EmberdeepTimeOfDay.LastPlayedStage=stage;
            if(snap){Current=Target;blend=1;}else{from=Current;blend=0;}
            lampDirty=true;Apply();
        }

        void LateUpdate()
        {
            if(stageSource!=null)
            {
                int stage=stageSource();
                // The first frame snaps (a scene opens on its own level); a later stage change is the next level: it eases.
                if(!seen || stage!=Stage || HourAt(stage)!=shownHour)Show(stage,!seen);
                seen=true;
            }
            if(blend<1)
            {
                blend=Mathf.Min(1,blend+Mathf.Min(Time.unscaledDeltaTime,.1f)/EaseSeconds);
                Current=blend>=1?Target:EmberdeepTimeOfDay.Lerp(from,Target,Mathf.SmoothStep(0,1,blend));lampDirty=true;
            }
            Apply();
        }

        public void Apply()
        {
            var look=Current;float night=Mathf.Clamp01(Night);
            if(!Mathf.Approximately(night,appliedNight)){appliedNight=night;lampDirty=true;}
            var grade=look.Grade;grade.a*=1-night;
            AppliedGrade=grade;Shader.SetGlobalVector(EmberdeepTimeOfDay.DayGradeId,grade);
            if(driveAmbient && RenderSettings.ambientLight!=look.Ambient)RenderSettings.ambientLight=look.Ambient;
            if(!Sky)Sky=GetComponent<EmberdeepImmersiveSky>();
            if(Sky)Sky.SetDay(look);
            if(!Lamp)return;
            bool held=holdLamp!=null && holdLamp();
            if(held){lampDirty=true;return;}
            // Intensity and colour every frame (cheap, and the outcome view's restore never sticks a stale stage); the
            // rotation only when the look moved.
            Lamp.color=night>=1?EmberdeepTimeOfDay.EveningSun:Color.Lerp(look.Sun,EmberdeepTimeOfDay.EveningSun,night);
            Lamp.intensity=night>=1?EmberdeepTimeOfDay.EveningIntensity:Mathf.Lerp(look.Intensity,EmberdeepTimeOfDay.EveningIntensity,night);
            if(!lampDirty)return;
            lampDirty=false;
            Lamp.shadowStrength=Mathf.Lerp(look.Shadow,EmberdeepTimeOfDay.EveningShadow,night);
            Lamp.transform.localRotation=Quaternion.Slerp(EmberdeepTimeOfDay.SunRotation(look),Quaternion.Euler(EmberdeepTimeOfDay.EveningEuler),night);
        }

        // The bound level's own hour, else the campaign's at that stage (EmberdeepTimeOfDay.HourFor).
        float HourAt(int stage)
        {
            var level=levelSource?.Invoke();
            return level!=null?EmberdeepTimeOfDay.HourOf(level,Mathf.Max(0,stage)):EmberdeepTimeOfDay.HourFor(stage);
        }

        void OnDisable()=>EmberdeepTimeOfDay.ClearGlobals();
        void OnDestroy()=>EmberdeepTimeOfDay.ClearGlobals();
    }
}
