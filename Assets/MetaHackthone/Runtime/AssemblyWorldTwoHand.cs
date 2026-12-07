using System.Linq;
using UnityEngine;

namespace PhysicalAssembly
{
    // Two-hand holds: a second hand may join the hold of the part another hand already
    // holds. The hold keeps its owner key; the combined pose of both hands drives it.
    // Releasing either hand returns to a one-hand hold without a snap; the final
    // one-hand release attaches as usual.
    public sealed partial class AssemblyWorld
    {
        public bool TwoHandGrab;
        public float TwoHandMinSpan=.10f;
        public bool IsAssisting(int hand) => AssistedHold(hand)!=null;
        public bool IsTwoHanded(int hand) => PairHold(hand,out _)!=null;
        public int PairedHand(int hand)
        {
            var h=PairHold(hand,out bool owner);
            return h==null?-1:owner?h.assist:OwnerOf(h);
        }
        Hold AssistedHold(int hand)
        {
            if(hand<0) return null;
            foreach(var h in holds.Values) if(h.assist==hand) return h;
            return null;
        }
        Hold PairHold(int hand,out bool owner)
        {
            owner=holds.TryGetValue(hand,out var h) && h.assist>=0;
            if(owner) return h;
            return AssistedHold(hand);
        }
        int OwnerOf(Hold h)
        {
            foreach(var kv in holds) if(kv.Value==h) return kv.Key;
            return -1;
        }
        bool TryJoinHold(int hand,AssemblyPart part,Pose pose)
        {
            if(!TwoHandGrab || !ConstrainBuildMotion || hand<0 || hand>1 || IsBusy) return false;
            foreach(var kv in holds)
            {
                var h=kv.Value;
                if(h.selected!=part) continue;
                if(kv.Key<0 || kv.Key>1 || kv.Key==hand || h.assist>=0 || h.parts.Any(IsReserved)) return false;
                if(Rules!=null && (!Rules.CanTransferHold(kv.Key,hand,part) || !Rules.PrepareGrab(hand,part,pose))) return false;
                // Ray-dragged holds have no meaningful wrist pose to combine.
                if(DragBuilder && DragBuilder.HasAim(part,out _)) return false;
                h.assist=hand; h.ownerPose=h.desired; h.assistPose=pose; h.ownerFrozen=h.assistFrozen=false;
                h.pair=new TwoHandGrip(TwoHandMinSpan);
                Rebase(h,h.pair.Begin(h.ownerPose,h.assistPose));
                HoldVersion++; HoldsChanged?.Invoke();
                NotifyInteraction(AssemblyInteractionKind.Grab,part,pose.position);
                return true;
            }
            return false;
        }
        // Stores one member's pose. Returns false when the hand is not part of a pair.
        bool SetPairPose(int hand,Pose pose)
        {
            var h=PairHold(hand,out bool owner);
            if(h==null) return false;
            bool wasFrozen=owner?h.ownerFrozen:h.assistFrozen;
            if(owner) { h.ownerPose=pose; h.ownerFrozen=false; } else { h.assistPose=pose; h.assistFrozen=false; }
            if(h.ownerFrozen || h.assistFrozen) return true;
            // After a freeze, restart the pair from the current poses so nothing jumps.
            if(wasFrozen) Rebase(h,h.pair.Begin(h.ownerPose,h.assistPose));
            else h.desired=h.pair.Evaluate(h.ownerPose,h.assistPose);
            return true;
        }
        bool FreezePairMember(int hand)
        {
            var h=PairHold(hand,out bool owner);
            if(h==null) return false;
            if(owner?h.ownerFrozen:h.assistFrozen) return true;
            bool otherFrozen=owner?h.assistFrozen:h.ownerFrozen;
            if(owner) h.ownerFrozen=true; else h.assistFrozen=true;
            if(!otherFrozen) Rebase(h,h.spring!=null?h.spring.Pose:h.desired);
            return true;
        }
        bool ReleasePairMember(int hand)
        {
            var h=PairHold(hand,out bool owner);
            if(h==null) return false;
            if(owner)
            {
                int remaining=h.assist; var pose=h.assistPose;
                DropAssist(h); holds.Remove(hand); holds.Add(remaining,h);
                DragBuilder?.ClearAim(hand);
                // The remaining hand keeps driving with its own grab pose, so rebase onto it.
                Rebase(h,pose);
            }
            else
            {
                var pose=h.ownerPose;
                DropAssist(h);
                Rebase(h,pose);
            }
            HoldVersion++; HoldsChanged?.Invoke();
            return true;
        }
        void DropAssist(Hold h)
        {
            h.assist=-1; h.pair=null; h.ownerFrozen=h.assistFrozen=false;
        }
    }
}
