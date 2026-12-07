using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FireRescue
{
    // The level gym's Play this level (Docs/Emberdeep/LevelGym.md): Play opens the fireground straight into the level's
    // Plan at a campaign slot, on the desktop path, at the level's own hour (EmberdeepSession.PlaytestLevel, taken by
    // FireRescueGame.Start; FireRun.StartPlaytest; EmberdeepDaylight reads the played level's hour). The campaign saves to
    // a scratch file while it runs. EditorSceneManager.playModeStartScene makes Play load the fireground and the editor
    // come back to the scenes it had (the gym) when Play stops. While it plays, an edit in the gym saves to the asset and
    // goes into the run's LevelOverride, so the game's RESTART LEVEL (or the gym's Restart level) builds the edited level.
    [InitializeOnLoad]
    public static class EmberdeepGymPlay
    {
        public const string FireScenePath="Assets/FireRescue/Scenes/"+EmberdeepSession.FireScene+".unity";
        const string KeyAsset="EmberdeepLevelGym.PlayAsset",KeyStage="EmberdeepLevelGym.PlayStage",KeyStart="EmberdeepLevelGym.PlayStartScene";

        static EmberdeepGymPlay()
        {
            EditorApplication.playModeStateChanged+=Changed;
            // A domain reload on the way into Play (Enter Play Mode options off) drops the runtime static: set it again.
            if(EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying && Pending)Arm(PlayingAsset,SessionState.GetInt(KeyStage,0));
        }
        public static bool Pending=>!string.IsNullOrEmpty(SessionState.GetString(KeyAsset,""));
        // The level being playtested (set from Play this level until Play stops).
        public static EmberdeepLevelAsset PlayingAsset=>AssetDatabase.LoadAssetAtPath<EmberdeepLevelAsset>(SessionState.GetString(KeyAsset,""));
        public static int PlayingStage=>SessionState.GetInt(KeyStage,0);
        public static bool Playing(EmberdeepLevelAsset asset)=>EditorApplication.isPlaying && asset && PlayingAsset==asset;

        // Starts Play on the level. why: what stopped it (a level that cannot lay out, Play already on, scenes not saved).
        public static bool Play(EmberdeepLevelAsset asset,int stage,out string why)
        {
            why=null;
            if(!asset){why="no level";return false;}
            if(EditorApplication.isPlayingOrWillChangePlaymode){why="Play is already on";return false;}
            try{_=asset.ToLevel().Trees;}catch(System.ArgumentException e){why=e.Message;return false;}
            var scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(FireScenePath);
            if(!scene){why="no fireground scene at "+FireScenePath;return false;}
            EmberdeepLevelTools.Save(asset);
            // The gym scene's only saved content is its root; save it quietly so Play does not ask.
            var active=EditorSceneManager.GetActiveScene();
            if(active.path==EmberdeepGymPreview.ScenePath && active.isDirty)EditorSceneManager.SaveScene(active);
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()){why="the open scenes were not saved";return false;}
            SessionState.SetString(KeyAsset,AssetDatabase.GetAssetPath(asset));SessionState.SetInt(KeyStage,stage);
            SessionState.SetString(KeyStart,EditorSceneManager.playModeStartScene?AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene):"");
            Arm(asset,stage);
            EditorSceneManager.playModeStartScene=scene;
            EditorApplication.EnterPlaymode();
            return true;
        }
        static void Arm(EmberdeepLevelAsset asset,int stage)
        {
            if(!asset)return;
            EmberdeepSession.PlaytestLevel=asset.ToLevel();EmberdeepSession.PlaytestStage=stage;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(!Pending)return;
            switch(state)
            {
                case PlayModeStateChange.EnteredPlayMode:RestoreStartScene();break;
                case PlayModeStateChange.ExitingPlayMode:EmberdeepSession.EndPlaytest();break;
                case PlayModeStateChange.EnteredEditMode:
                    EmberdeepSession.EndPlaytest();RestoreStartScene();
                    SessionState.EraseString(KeyAsset);SessionState.EraseInt(KeyStage);
                    break;
            }
        }
        static void RestoreStartScene()
        {
            string path=SessionState.GetString(KeyStart,"");
            EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(path)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        // ---- While it plays ------------------------------------------------------------------------------------------
        public static FireRescueGame Game=>EditorApplication.isPlaying?Object.FindFirstObjectByType<FireRescueGame>():null;
        // After an edit: the running playtest of this asset takes the edited level at its next RESTART LEVEL / NEXT.
        public static bool Apply(EmberdeepLevelAsset asset)
        {
            if(!Playing(asset))return false;
            try{var level=asset.ToLevel();_=level.Trees;EmberdeepSession.Run.LevelOverride=level;return true;}
            catch(System.ArgumentException){return false;}
        }
        // RESTART LEVEL now, with the edited level (the game's retry).
        public static bool Restart(EmberdeepLevelAsset asset)
        {
            var game=Game;if(!game || !Apply(asset))return false;
            game.RetrySector();return true;
        }
    }
}
