using System;
using UnityEngine;

namespace FireRescue
{
    // Item 4 (owner 2026-12-06): each field tree's look (EmberdeepTreeLook: variant, scale, turn, crown tint, height), laid
    // out with the field (StartStage, right after the tiles' lifts), so the fireground, the level gym preview and the level
    // bot read the same trees. Tree.Height follows it: the splash column (ColumnPoint) and the view's flames scale by it.
    // The fire rules (catch, burn, spread) never read it.
    public sealed partial class FireRun
    {
        EmberdeepTreeLook.Look[] treeLooks=Array.Empty<EmberdeepTreeLook.Look>();
        Tree[] treeLooksOf;
        // One per tree, in Trees order (re-laid if Trees was replaced since).
        public EmberdeepTreeLook.Look[] TreeLooks{get{if(treeLooksOf!=Trees)ApplyTreeLooks();return treeLooks;}}
        public EmberdeepTreeLook.Look TreeLook(int i){var looks=TreeLooks;return i>=0 && i<looks.Length?looks[i]:EmberdeepTreeLook.Typical;}
        // The level's Id (progress keys on it too), so a level keeps its trees wherever it sits in the order; the legacy
        // flow's generated fields by incident.
        public string TreeLookKey=>Level!=null?Level.Id:"legacy-"+IncidentIndex;
        // The cabins' ground points (on their lift): trees in front of one keep it in view (EmberdeepTreeLook.CabinCeiling).
        public Vector3[] CabinGrounds()
        {
            int n=0;foreach(var p in Props)if(p.Kind==FirePropKind.Cabin)n++;
            var at=new Vector3[n];n=0;
            foreach(var p in Props)if(p.Kind==FirePropKind.Cabin)at[n++]=p.Position-Vector3.up*TrunkColumn;
            return at;
        }
        void ApplyTreeLooks()
        {
            treeLooksOf=Trees;treeLooks=EmberdeepTreeLook.For(TreeLookKey,Trees,CabinGrounds());
            for(int i=0;i<Trees.Length;i++)Trees[i].Height=treeLooks[i].Height;
        }
    }
}
