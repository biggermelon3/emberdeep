using System.Linq;
using ShapeOfMemory;
using TMPro;
using UnityEngine;

namespace FireRescue
{
    public sealed partial class EmberdeepCamp
    {
        const float Overture=2.4f, Solo=3.6f;
        Transform creditsPage;
        EmberdeepSheepView dancers;
        TextMesh creditsHeading,creditsCaption;
        Material linen;
        float danceTime;
        int lastSolo;
        string[] cast;
        // FOREST SAVED only on the way back from beating the last level (EmberdeepSession.RequestVictoryCredits), after the
        // night finale (EmberdeepCamp.Finale.cs: the night holds through these credits); from the menu the page is plain
        // CREDITS (owner 2026-12-03: it said FOREST SAVED on a fresh game).
        bool creditsAfterVictory;
        EmberdeepLocalizedText creditsText;
        // Each name dances as its own animal (owner 2026-12-05). Matched on the name's words, case ignored; anyone else is
        // a sheep.
        public static readonly (string Name,EmberdeepAnimal Animal)[] CastAnimals=
        {
            ("yiyang",EmberdeepAnimal.Hog),("dan qiao",EmberdeepAnimal.Jackrabbit),("anran",EmberdeepAnimal.Bear),
            ("lei qian",EmberdeepAnimal.Sheep),("chenghao",EmberdeepAnimal.Deer),("ruizhe",EmberdeepAnimal.Raccoon),
        };
        // Third-party sounds on the credits page (Docs/Emberdeep/AnimalSounds.md). The raccoon's call is CC BY 3.0, which asks
        // for this credit; the rest are CC0 or public domain, named as thanks. Proper names and licence: kept in English.
        public const string SoundCredit="Animal sounds: Freesound, Wikimedia Commons, US National Park Service"; // all CC0 or public domain since the raccoon swap (2026-12-06)
        // The music (EmberdeepMusic, Docs/Emberdeep/Music.md): "Thatched Villagers" (CC BY 4.0) and "Enchanted Festival"
        // (CC BY 3.0) ask for this credit; "Minstrel Dance" is CC0, named as thanks. Two lines, kept in English.
        public const string MusicCredit="Music: \"Minstrel Dance\" by RandomMind (CC0), \"Thatched Villagers\" by Kevin MacLeod, incompetech.com (CC BY 4.0),\n"
            +"\"Enchanted Festival\" by Matthew Pablo, matthewpablo.com (CC BY 3.0)";
        public static EmberdeepAnimal CastAnimal(string name)
        {
            var lower=(name??"").ToLowerInvariant();
            foreach(var (who,animal) in CastAnimals)if(lower.Contains(who))return animal;
            return EmberdeepAnimal.Sheep;
        }

        // Owner 2026-12-05: CREDITS from the menu after the victory's credits showed the old heading for a frame. The first
        // frame drawn already has the final heading in the final face: the page is built (and its new labels handed to
        // EmberdeepLocalizedText at once, not at its next .25 s scan: the first open showed the English heading in the
        // fallback font for up to a quarter second), the heading, caption and dancers are set and localized, and only then
        // does the page show. EmberdeepFinalePlayTests.CreditsHeadingIsRightOnItsFirstFrame checks it in en and zh-Hans.
        void OpenCredits(bool victory)
        {
            creditsAfterVictory=victory;
            if(!creditsPage)BuildCredits();
            StartCurtainCall();
            ShowPage(MenuPage.Credits);
        }
        public bool CreditsAfterVictory=>creditsAfterVictory;
        public string CreditsHeading=>creditsHeading?creditsHeading.text:null;

        void BuildCredits()
        {
            creditsPage=Page("Forest curtain call");
            cast=MemoryCredits.Load().Names.ToArray();
            var honey=new Color(1,.79f,.48f);
            linen=new Material(boardMaterial);
            linen.SetColor("_BaseColor",new Color(.95f,.72f,.41f));
            creditsHeading=EmberdeepLocalizedText.Title(Text(creditsPage,"CREDITS",new Vector3(0,.295f,-.035f),.031f,honey));
            creditsCaption=Text(creditsPage,"",new Vector3(0,.221f,-.035f),.014f,Color.white);
            // Two fixed tiers leave a stable horizon while each soloist crosses the apron.
            Shape("Chorus riser",creditsPage,new Vector3(0,.002f,-.105f),new Vector3(.82f,.009f,.12f),buttonMaterial);
            Shape("Solo apron",creditsPage,new Vector3(0,-.18f,-.18f),new Vector3(.65f,.009f,.21f),buttonMaterial);
            for(int lamp=0;lamp<13;lamp++)
                Shape("Amber footlight",creditsPage,new Vector3((lamp-6)*.05f,-.179f,-.286f),new Vector3(.009f,.006f,.007f),linen,PrimitiveType.Sphere);
            dancers=creditsPage.gameObject.AddComponent<EmberdeepSheepView>();
            dancers.BuildFlock(cast.Length,cast.Select(CastAnimal).ToArray());
            for(int i=0;i<cast.Length;i++)
            {
                // The patch is sewn on the animal's flank at its body (root space). It stays on the root, so its text keeps its
                // shape while the Bounce squashes the body.
                var body=dancers.SheepRoot(i);
                var sash=Shape("Embroidered name patch",body,dancers.FlankOf(i),new Vector3(.092f,.33f,.64f),linen,PrimitiveType.Sphere);
                var label=new GameObject(cast[i]).AddComponent<TextMeshPro>();
                label.transform.SetParent(body,false);
                label.transform.localPosition=sash.transform.localPosition+Vector3.right*.049f;
                label.transform.localRotation=Quaternion.Euler(0,-90,0);
                label.rectTransform.sizeDelta=new Vector2(.47f,.24f);
                label.enableAutoSizing=true;label.fontSizeMin=.1f;label.fontSizeMax=2;
                label.textWrappingMode=TextWrappingModes.NoWrap;label.alignment=TextAlignmentOptions.Center;
                label.fontStyle=FontStyles.Bold;label.color=new Color(.17f,.085f,.045f);
                label.text=cast[i].Replace(" ","\n");
            }
            Text(creditsPage,SoundCredit,new Vector3(0,-.347f,-.035f),.0072f,new Color(1,.9f,.76f,.8f)).name="Sound credits";
            Text(creditsPage,MusicCredit,new Vector3(0,-.378f,-.035f),.0072f,new Color(1,.9f,.76f,.8f)).name="Music credits";
            Control(creditsPage,"Replay credits","REPLAY",new Vector3(-.148f,-.30f,ControlZ),new Vector2(.27f,.07f),StartCurtainCall,EmberdeepUiIcons.Retry);
            Control(creditsPage,"Leave credits","BACK",new Vector3(.148f,-.30f,ControlZ),new Vector2(.27f,.07f),()=>ShowPage(MenuPage.Main),EmberdeepUiIcons.Back);
            creditsText=GetComponent<EmberdeepLocalizedText>();
            if(creditsText)creditsText.RefreshLabels(); // registers the new labels now (rescan)
        }

        void StartCurtainCall()
        {
            danceTime=0;
            lastSolo=-2;
            TickCredits(0);
        }

        void TickCredits(float dt)
        {
            danceTime+=Mathf.Min(dt,.1f);
            float sequence=(danceTime-Overture)/Solo;
            int solo=Mathf.FloorToInt(sequence);
            bool finale=solo>=cast.Length;
            if(lastSolo!=solo)
            {
                creditsHeading.text=finale?"THANK YOU":creditsAfterVictory?"FOREST SAVED":"CREDITS";
                creditsCaption.text=solo<0?"EMBERDEEP":finale?"EMBERDEEP":cast[solo];
                lastSolo=solo;
                // Localized here, whoever called (OpenCredits writes before the page shows), not at the end of the frame.
                if(creditsText)creditsText.RefreshLabels(false);
            }
            for(int i=0;i<cast.Length;i++)
            {
                float beat=danceTime*Mathf.PI*2f/1.1f+i*.75f;
                float x=cast.Length==1?0:Mathf.Lerp(-.34f,.34f,(float)i/(cast.Length-1));
                var home=new Vector3(x,.01f,-.10f);
                float t=sequence-i;
                float focus=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.22f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((1-t)/.22f));
                var at=Vector3.Lerp(home,new Vector3(0,-.17f,-.21f),focus);
                at.y+=Mathf.Sin(focus*Mathf.PI)*.045f+Mathf.Abs(Mathf.Sin(beat))*.009f;
                var sheep=dancers.SheepRoot(i);
                sheep.localPosition=at;
                sheep.localScale=Vector3.one*Mathf.Lerp(.115f,.285f,focus);
                sheep.localRotation=Quaternion.Euler(0,Mathf.Lerp(52,73,focus)+4*Mathf.Sin(beat),4*Mathf.Cos(beat));
                dancers.Dance(i,beat,focus);
            }
        }
    }
}
