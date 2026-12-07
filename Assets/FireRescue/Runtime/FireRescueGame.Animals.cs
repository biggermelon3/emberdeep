using UnityEngine;
namespace FireRescue
{
    public sealed partial class FireRescueGame
    {
        readonly EmberdeepSheepInteraction sheepInteraction=new();
        public EmberdeepSheepInteraction SheepInteraction=>sheepInteraction;
        void ReadSheepHands(float dt)
        {
            if(ShopOpen || QuitConfirmationOpen || QuitRequested || RimBlocksPlay || Run.Phase==FirePhase.Lost || Run.Supply.Locked)
            {sheepInteraction.Reset();return;}
            var left=toolHands[0];var right=toolHands[1];
            bool leftFree=SheepHandFree(0),rightFree=SheepHandFree(1);
            if(!leftFree)left.Valid=false;
            if(!rightFree)right.Valid=false;
            sheepInteraction.PetAllowed=PetPhase(Run.Phase);sheepInteraction.PinchAllowed=SheepPinchPhase(Run.Phase);
            sheepInteraction.Step(Run,Arena,left,right,dt,NearestSheepFinger(true),NearestSheepFinger(false),
                leftFree?pieceHands[0]:default,rightFree?pieceHands[1]:default);
        }
        bool SheepHandFree(int hand)=>!ToolOwnsHand(hand) && !(refill.OwnsControl && refill.OperatingHand==hand)
            && !palmMagic.Casting && !PieceClaimsHand(hand) && !SpellOwnsHand(hand);
        public static bool PetPhase(FirePhase phase)=>phase==FirePhase.Cleared || phase==FirePhase.Won;
        // Pinching a sheep up is for Plan and after the clear, never while the fire burns (owner 2026-12-04).
        public static bool SheepPinchPhase(FirePhase phase)=>phase!=FirePhase.Fighting;
        Vector3? NearestSheepFinger(bool left)
        {
            Vector3? closest=null;float best=.045f;
            var hand=pieceHands[left?0:1];
            for(int f=0;f<5;f++)if(hand.HasTip(f))foreach(var a in Run.Animals)
            {
                var tip=hand.Tip(f);
                float distance=Vector3.Distance(tip,Arena.TransformPoint(EmberdeepSheepInteraction.Center(a)));
                if(distance<best){best=distance;closest=tip;}
            }
            return closest;
        }
    }
}
