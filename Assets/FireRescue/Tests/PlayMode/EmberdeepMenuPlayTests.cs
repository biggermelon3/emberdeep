using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Synthetic system pointer poses and joint distances use the production collider/input path.
    // These Editor tests do not substitute for headset tracking or comfort verification.
    public sealed class EmberdeepMenuPlayTests
    {
        const string SoundKey="Emberdeep.Sound";
        const float Open=.04f,Closed=.01f,Dt=.02f;
        EmberdeepCamp camp;
        [UnityTest]
        public IEnumerator CreditsPreviewDancesAndReturnsWithoutChangingTheExpedition()
        {
            var run=EmberdeepSession.Run;
            var head=camp.Player.ViewCamera.transform;
            var position=head.position;var rotation=head.rotation;
            camp.SettingsButton("Credits").Press();
            camp.enabled=true;
            Assert.AreEqual(EmberdeepCamp.MenuPage.Credits,camp.ActivePage);
            var dancers=camp.MenuRoot.GetComponentInChildren<EmberdeepSheepView>();
            Assert.NotNull(dancers);
            Assert.AreEqual(6,dancers.Count);
            Assert.IsTrue(dancers.Authored);
            var names=new[]{"Anran Gong","Chenghao Li","Yiyang Li","Lei Qian","Dan Qiao","Ruizhe Shen"};
            for(int i=0;i<dancers.Count;i++)
            {
                Assert.NotNull(dancers.SheepRoot(i).Find(names[i]));
                Assert.AreEqual(EmberdeepCamp.CastAnimal(names[i]),dancers.KindOf(i),names[i]+" dances as their own animal");
            }
            // The dance moves the rig (owner 2026-12-05: the Quirky animals; their body bone bounces on the beat).
            var body=dancers.BodyOf(0);
            var first=body.localRotation;var firstAt=body.localPosition;
            yield return new WaitForSecondsRealtime(.15f);
            Assert.True(Quaternion.Angle(first,body.localRotation)>1 || (body.localPosition-firstAt).magnitude>1e-4f,"the dancer moves");
            Assert.AreEqual(position,head.position);
            Assert.AreEqual(rotation,head.rotation);
            camp.SettingsButton("Replay credits").Press();
            camp.SettingsButton("Leave credits").Press();
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            Assert.AreSame(run,EmberdeepSession.Run);
        }
        bool hadSoundPreference;
        int soundPreference;
        float audioVolume;
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode editorInput;

        EmberdeepSettingsPrefs savedOptions;
        [UnitySetUp] public IEnumerator LoadPlacedCamp()
        {
            savedOptions=EmberdeepSettingsPrefs.Save();
            hadSoundPreference=PlayerPrefs.HasKey(SoundKey);
            soundPreference=PlayerPrefs.GetInt(SoundKey,1);audioVolume=AudioListener.volume;
            background=InputSystem.settings.backgroundBehavior;
            editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            EmberdeepSession.NewExpedition();
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);
            yield return null;yield return null;
            camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);
            camp.SendMessage("OnApplicationFocus",true);
            yield return WaitPlaced();
            // Prevent LateUpdate's desktop input from replacing the injected joint samples.
            camp.enabled=false;Physics.SyncTransforms();
        }

        [TearDown] public void RestorePreferencesAndInput()
        {
            try
            {
                if(hadSoundPreference)PlayerPrefs.SetInt(SoundKey,soundPreference);
                else PlayerPrefs.DeleteKey(SoundKey);
                savedOptions?.Restore();
                PlayerPrefs.Save();
            }
            finally
            {
                AudioListener.volume=audioVolume;
                InputSystem.settings.backgroundBehavior=background;
                InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
                if(camp)camp.enabled=false;
            }
        }

        [UnityTest] public IEnumerator ARealButtonRequiresAHandRayInsteadOfHeadGaze()
        {
            camp.ShowPage(EmberdeepCamp.MenuPage.Main);
            Capture("Logs/Emberdeep-Menu-Main.png");
            var button=Button("Settings");var ray=RayTo(button);
            for(int i=0;i<10;i++)camp.ProcessMenuInput(ray,true,false,float.PositiveInfinity,false,float.PositiveInfinity,Dt);
            Assert.IsNull(camp.HoveredButton);Assert.IsFalse(button.IsHovered,"Head direction alone must not select a hand target");
            Assert.IsFalse(button.transform.parent.Find("Settings ray outline").gameObject.activeSelf);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            Assert.IsTrue(camp.GetComponentsInChildren<TextMesh>().Any(t=>t.text==EmberdeepCamp.HandPrompt));
            for(int i=0;i<10;i++)camp.ProcessMenuInput(ray,true,true,Open,false,float.PositiveInfinity,Dt);
            Assert.AreSame(button,camp.HoveredButton);Assert.IsTrue(button.IsHovered);
            Assert.IsTrue(button.transform.parent.Find("Settings ray outline").gameObject.activeSelf);
            Assert.IsTrue(camp.GetComponentsInChildren<LineRenderer>().Any(l=>l.enabled && l.name.Contains("contextual hand ray")));
            Capture("Logs/Emberdeep-Menu-Hover.png");
            var miss=new Ray(ray.origin,Vector3.up);
            camp.ProcessMenuInput(miss,true,true,Open,false,float.PositiveInfinity,Dt);
            Assert.IsNull(camp.HoveredButton);Assert.IsFalse(button.IsHovered);
            // Headset test 2 (2026-11-22): away from the sign the ray steps down (it stood beside the palm-water aim).
            Assert.IsFalse(camp.MenuInput.RayVisible(0));
            for(int i=0;i<10;i++)camp.ProcessMenuInput(miss,true,true,Open,false,float.PositiveInfinity,Dt);
            Assert.IsFalse(camp.GetComponentsInChildren<LineRenderer>().Any(l=>l.enabled && l.name.Contains("contextual hand ray")),"gone after its short fade");
            // Near the sign, beside a button, it is back so the player can find the next button.
            var beside=new Ray(ray.origin,button.transform.position+button.transform.right*(button.transform.lossyScale.x*.5f+.04f)-ray.origin);
            camp.ProcessMenuInput(beside,true,true,Open,false,float.PositiveInfinity,Dt);
            Assert.IsNull(camp.HoveredButton);Assert.IsTrue(camp.MenuInput.RayVisible(0));
            Assert.IsTrue(camp.GetComponentsInChildren<LineRenderer>().Any(l=>l.enabled && l.name.Contains("contextual hand ray")),"Camp shows the ray near the sign so the player can find the next button");
            camp.ProcessMenuInput(ray,false,true,Closed,true,Closed,Dt);
            Assert.IsNull(camp.HoveredButton);Assert.IsFalse(button.IsHovered);
            yield return null;
        }

        // Headset test 2 (2026-11-22): the water hand drew its menu ray beside its palm-water aim. While its ray is up (on or
        // near the sign) the palm aim steps aside; pointed away, the hand is free again once the line has faded.
        [UnityTest] public IEnumerator WaterHandRayNearTheSignTakesThePalmAimOffThatHand()
        {
            var play=camp.Play;Assert.NotNull(play);Assert.IsTrue(play.Built);
            int water=play.WaterHandLeft?0:1;
            var button=Button("Settings");var ray=RayTo(button);
            var beside=new EmberdeepHandRay.Sample(true,new Ray(ray.origin,button.transform.position+button.transform.right*(button.transform.lossyScale.x*.5f+.04f)-ray.origin),Open);
            var away=new EmberdeepHandRay.Sample(true,new Ray(ray.origin,Vector3.down),Open);
            void Sample(EmberdeepHandRay.Sample sample)=>camp.ProcessHandMenuInput(water==0?sample:default,water==1?sample:default,true,Dt);
            Sample(away);Assert.IsFalse(play.WaterRayUp,"pointing at the island: the palm aim owns this hand");
            Sample(beside);Assert.IsTrue(play.WaterRayUp,"near the sign: the ray owns it");Assert.IsNull(camp.HoveredButton);
            Sample(new EmberdeepHandRay.Sample(true,ray,Open));Assert.IsTrue(play.WaterRayUp);Assert.AreSame(button,camp.HoveredButton);
            Sample(away);Assert.IsFalse(camp.MenuInput.RayVisible(water));Assert.IsTrue(play.WaterRayUp,"until its line has faded");
            for(int i=0;i<10;i++)Sample(away);
            Assert.IsFalse(play.WaterRayUp);
            camp.ProcessHandMenuInput(water==1?beside:default,water==0?beside:default,true,Dt);
            Assert.IsFalse(play.WaterRayUp,"the other hand's ray leaves the water hand free");
            yield return null;
        }

        [UnityTest] public IEnumerator LeftHandNavigatesSettingsAndQuitWithoutHeldPinchClickThrough()
        {yield return NavigatePages(true);}

        [UnityTest] public IEnumerator RightHandNavigatesSettingsAndQuitWithoutHeldPinchClickThrough()
        {yield return NavigatePages(false);}

        [UnityTest] public IEnumerator LeftSystemPointerClicksVisibleButtonAwayFromHeadCenter()
        {yield return HandRaySelection(true);}

        [UnityTest] public IEnumerator RightSystemPointerClicksVisibleButtonAwayFromHeadCenter()
        {yield return HandRaySelection(false);}

        IEnumerator HandRaySelection(bool left)
        {
            var button=Button("Settings");var view=camp.Player.ViewCamera;var camera=view.transform;
            var oldRotation=camera.rotation;float oldFov=view.fieldOfView,oldAspect=view.aspect;
            Vector3 origin=camera.position+camera.right*(left?-.18f:.18f)-camera.up*.12f+camera.forward*.2f;
            var pointer=new Pose(origin,Quaternion.LookRotation(button.transform.position-origin));
            var tracker=new EmberdeepHandRay();
            var miss=new EmberdeepHandRay.Sample(true,new Ray(origin,Vector3.up),Open);
            // Keep the target in peripheral view, outside the head-center ray.
            // An offscreen target is deliberately ineligible in the current interaction.
            view.fieldOfView=90;view.aspect=1;camera.rotation=Quaternion.Euler(0,30,0);
            try
            {
                var viewport=view.WorldToViewportPoint(button.transform.position);
                Assert.That(viewport.x,Is.InRange(0f,1f));Assert.That(viewport.y,Is.InRange(0f,1f));Assert.Greater(viewport.z,0);
                Assert.IsFalse(button.GetComponent<Collider>().Raycast(new Ray(camera.position,camera.forward),out _,3),"The head-center ray does not aim at this button");
                for(int i=0;i<8;i++)
                {
                    var pointed=tracker.FromPointerPose(true,pointer,Open);
                    camp.ProcessHandMenuInput(left?pointed:miss,left?miss:pointed,true,Dt);
                }
                Assert.AreSame(button,camp.HoveredButton);Assert.IsTrue(button.IsHovered);
                miss.Pinch=Closed;
                var open=tracker.FromPointerPose(true,pointer,Open);
                camp.ProcessHandMenuInput(left?open:miss,left?miss:open,true,Dt);
                Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage,"The other hand cannot click this ray's target");
                // Small pointer movement during pinch remains on the intended button;
                // the curling fingertip is no longer an aiming input.
                pointer.position-=Vector3.up*.018f;
                var closed=tracker.FromPointerPose(true,pointer,Closed);
                camp.ProcessHandMenuInput(left?closed:miss,left?miss:closed,true,Dt);
                Assert.AreEqual(EmberdeepCamp.MenuPage.Settings,camp.ActivePage);
                Assert.IsFalse(camp.MenuInput.OwnsInput,"Opening a modal clears both hands' ownership");
            }
            finally{camera.rotation=oldRotation;view.fieldOfView=oldFov;view.aspect=oldAspect;}
            yield return null;
        }

        [UnityTest] public IEnumerator LostPointingHandCannotBeReplacedByOtherPinchAndRecoveryMustReopen()
        {
            var ray=RayTo(Button("Settings"));
            var left=new EmberdeepHandRay.Sample(true,ray,Open);
            var right=new EmberdeepHandRay.Sample(true,new Ray(ray.origin,Vector3.up),Open);
            for(int i=0;i<8;i++)camp.ProcessHandMenuInput(left,right,true,Dt);
            left.Valid=false;right.Pinch=Closed;
            camp.ProcessHandMenuInput(left,right,true,Dt);
            Assert.IsNull(camp.HoveredButton);Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            left.Valid=true;left.Pinch=Closed;
            for(int i=0;i<10;i++)camp.ProcessHandMenuInput(left,right,true,Dt);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            left.Pinch=Open;for(int i=0;i<8;i++)camp.ProcessHandMenuInput(left,right,true,Dt);
            left.Pinch=Closed;camp.ProcessHandMenuInput(left,right,true,Dt);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Settings,camp.ActivePage);
            yield return null;
        }

        IEnumerator NavigatePages(bool left)
        {
            Select("Settings",left);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Settings,camp.ActivePage);
            Capture("Logs/Emberdeep-Menu-Settings.png");
            HoldOn("Back",left);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Settings,camp.ActivePage,"Held entry pinch must not press Back");
            Select("Back",left);Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            Select("Quit",left);Assert.AreEqual(EmberdeepCamp.MenuPage.QuitConfirmation,camp.ActivePage);
            Capture("Logs/Emberdeep-Menu-Quit.png");
            HoldOn("Yes, Quit",left);Assert.IsFalse(camp.QuitRequested,"Modal cannot reuse the opening pinch");
            Select("Cancel",left);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);Assert.IsFalse(camp.QuitRequested);
            yield return null;
        }

        // §10 options: the old Sound on/off toggle is now a SOUND volume slider (EmberdeepSettingsPlayTests covers the rest).
        [UnityTest] public IEnumerator SoundVolumeUsesPointingHandPinchAndHeldInputDoesNotStepAgain()
        {
            Select("Settings",true);EmberdeepAudioSettings.SetSfx(.5f);camp.RefreshSettings();
            Select("Sound down",false);
            Assert.That(EmberdeepAudioSettings.Sfx,Is.EqualTo(.4f).Within(.0001f));
            Assert.That(AudioListener.volume,Is.EqualTo(.4f).Within(.0001f));
            Assert.That(PlayerPrefs.GetFloat(EmberdeepAudioSettings.SfxKey),Is.EqualTo(.4f).Within(.0001f));
            HoldOn("Sound down",false);Assert.That(EmberdeepAudioSettings.Sfx,Is.EqualTo(.4f).Within(.0001f),"a held pinch steps once");
            // WorkshopButton debounces repeated presses using real unscaled time.
            yield return new WaitForSecondsRealtime(.5f);
            Select("Sound up",true);Assert.That(EmberdeepAudioSettings.Sfx,Is.EqualTo(.5f).Within(.0001f));Assert.IsTrue(camp.SoundEnabled);
        }

        [UnityTest] public IEnumerator RecenterUsesFreshEyeHeightAndHeadingThenRemainsAnchored()
        {
            var view=camp.Player.ViewCamera.transform;
            float floor=camp.Player.FloorHeight;
            var positions=new[]{new Vector3(.3f,floor+.95f,-.2f),new Vector3(-.4f,floor+1.8f,.25f)};
            var rotations=new[]{Quaternion.Euler(18,-105,0),Quaternion.Euler(-12,67,0)};
            for(int i=0;i<positions.Length;i++)
            {
                view.SetPositionAndRotation(positions[i],rotations[i]);
                camp.Recenter();Assert.IsFalse(camp.IsPlaced);Assert.IsFalse(camp.MenuRoot.gameObject.activeSelf);
                camp.enabled=true;yield return null;
                Assert.IsFalse(camp.IsPlaced,"One observation cannot establish fresh placement");
                yield return WaitPlaced();camp.enabled=false;
                var heading=Vector3.ProjectOnPlane(view.forward,Vector3.up).normalized;
                Assert.That(camp.MenuRoot.position.y,Is.EqualTo(view.position.y).Within(.001f));
                Assert.That(Vector3.Distance(camp.MenuRoot.position,view.position+heading*EmberdeepMenuPose.PanelDistance),Is.LessThan(.002f));
                Assert.That(Vector3.Angle(camp.MenuRoot.forward,heading),Is.LessThan(.1f));
                var anchoredPosition=camp.MenuRoot.position;var anchoredRotation=camp.MenuRoot.rotation;
                view.position+=Vector3.right*.2f;view.rotation=Quaternion.Euler(0,25,0);
                camp.enabled=true;yield return new WaitForSecondsRealtime(.12f);camp.enabled=false;
                Assert.That(Vector3.Distance(camp.MenuRoot.position,anchoredPosition),Is.LessThan(.001f));
                Assert.That(Quaternion.Angle(camp.MenuRoot.rotation,anchoredRotation),Is.LessThan(.1f));
            }
        }

        [UnityTest] public IEnumerator ConfirmQuitRequiresModalAndIsAnEditorNoOpAfterRequest()
        {
            if(!Application.isEditor)Assert.Ignore("Application.Quit must not terminate a player test runner");
            camp.ConfirmQuit();Assert.IsFalse(camp.QuitRequested);
            Select("Quit",true);Select("Yes, Quit",false);
            Assert.IsTrue(camp.QuitRequested);Assert.IsFalse(camp.Transitioning);
            yield return null;
            Assert.AreEqual(EmberdeepSession.CampScene,SceneManager.GetActiveScene().name);
            Assert.IsTrue(camp.gameObject.activeInHierarchy);
            camp.ConfirmQuit();Assert.IsTrue(camp.QuitRequested);
        }

        [UnityTest] public IEnumerator FingerOcclusionKeepsAimThenRequiresReleaseBeforeSettingsClick()
        {
            var button=Button("Settings");var sample=new EmberdeepHandRay.Sample(true,RayTo(button),Open);
            for(int i=0;i<8;i++)camp.ProcessHandMenuInput(sample,default,true,Dt);
            sample.PinchUnavailable=true;sample.Pinch=float.PositiveInfinity;
            for(int i=0;i<20;i++)camp.ProcessHandMenuInput(sample,default,true,Dt);
            Assert.AreSame(button,camp.HoveredButton);Assert.IsTrue(camp.MenuInput.RayVisible(0));
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            Directory.CreateDirectory("Logs/EmberdeepStableHands");Capture("Logs/EmberdeepStableHands/Editor-Hand-Menu.png");
            sample.PinchUnavailable=false;sample.Pinch=Closed;
            for(int i=0;i<20;i++)camp.ProcessHandMenuInput(sample,default,true,Dt);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            Select("Settings",true);Assert.AreEqual(EmberdeepCamp.MenuPage.Settings,camp.ActivePage);
            yield return null;
        }
        [UnityTest] public IEnumerator PauseAndFocusRecoveryCannotReuseAHeldMenuPinch()
        {
            var sample=new EmberdeepHandRay.Sample(true,RayTo(Button("Settings")),Open);
            for(int i=0;i<8;i++)camp.ProcessHandMenuInput(sample,default,true,Dt);
            camp.SendMessage("OnApplicationPause",true);camp.SendMessage("OnApplicationFocus",false);
            camp.SendMessage("OnApplicationFocus",true);
            sample.Pinch=Closed;camp.ProcessHandMenuInput(sample,default,true,Dt);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            camp.SendMessage("OnApplicationPause",false);camp.enabled=true;yield return WaitPlaced();camp.enabled=false;
            sample.Ray=RayTo(Button("Settings"));
            for(int i=0;i<20;i++)camp.ProcessHandMenuInput(sample,default,true,Dt);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            Select("Settings",true);Assert.AreEqual(EmberdeepCamp.MenuPage.Settings,camp.ActivePage);
        }
        [UnityTest] public IEnumerator NewGameStillRequiresHandPinchAndStartsFireground()
        {
            Assert.IsTrue(camp.GetComponent<CloudGarden.Integration.MetaShadowPlayer>().IndependentPortableAim);
            Assert.IsTrue(camp.MenuInput.ShowUnfocusedRays);
            var ray=RayTo(Button("New Game"));
            for(int i=0;i<200;i++)camp.ProcessMenuInput(ray,true,false,Open,false,Open,Dt);
            Assert.IsFalse(camp.Transitioning,"Head direction alone never enters the game");
            Select("New Game",false);Assert.IsTrue(camp.Transitioning);
            float deadline=Time.realtimeSinceStartup+15;
            while(SceneManager.GetActiveScene().name!=EmberdeepSession.FireScene && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.AreEqual(EmberdeepSession.FireScene,SceneManager.GetActiveScene().name);
            yield return null;yield return null;
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);
            Assert.IsTrue(game.GetComponent<CloudGarden.Integration.MetaShadowPlayer>().IndependentPortableAim);game.enabled=false;
        }
        WorkshopButton Button(string command)=>camp.GetComponentsInChildren<WorkshopButton>().Single(b=>b.Command==command);
        Ray RayTo(WorkshopButton button)
        {
            Physics.SyncTransforms();var origin=camp.Player.ViewCamera.transform.position;
            var ray=new Ray(origin,button.transform.position-origin);
            Assert.IsTrue(button.GetComponent<Collider>().Raycast(ray,out _,3),"Production button collider must be reachable");
            return ray;
        }
        void Select(string command,bool left)
        {
            var ray=RayTo(Button(command));
            for(int i=0;i<8;i++)camp.ProcessMenuInput(ray,true,left,Open,!left,Open,Dt);
            camp.ProcessMenuInput(ray,true,left,Closed,!left,Closed,Dt);
        }
        void HoldOn(string command,bool left)
        {
            var ray=RayTo(Button(command));
            for(int i=0;i<10;i++)camp.ProcessMenuInput(ray,true,left,Closed,!left,Closed,Dt);
        }
        IEnumerator WaitPlaced()
        {
            float deadline=Time.realtimeSinceStartup+10;int startFrame=Time.frameCount;
            while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            object Flag(string name)=>typeof(EmberdeepCamp).GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(camp);
            Assert.IsTrue(camp.IsPlaced,$"Menu failed to acquire stable placement: frames={Time.frameCount-startFrame}, focused={Flag("focused")}, paused={Flag("paused")}, enabled={camp.enabled}, xr={camp.Player.IsXR}, eye={camp.Player.ViewCamera.transform.position}, floor={camp.Player.FloorHeight}, dt={Time.unscaledDeltaTime}");
            yield return null;
        }
        void Capture(string path)
        {
            var camera=camp.Player.ViewCamera;var target=new RenderTexture(1920,1080,24);
            var prior=camera.targetTexture;var active=RenderTexture.active;
            var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
                Directory.CreateDirectory("Logs");File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=prior;RenderTexture.active=active;
                Object.Destroy(pixels);Object.Destroy(target);
            }
        }
    }
}
