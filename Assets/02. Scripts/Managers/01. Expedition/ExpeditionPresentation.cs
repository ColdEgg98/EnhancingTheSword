using UnityEngine;

namespace Expedition
{
    public sealed partial class ImpactEffects
    {
        internal static readonly string[] SoundNames="Swing Critical Flash Beam WhiteNight Bomb Thrust Storm Bolt Fuse Alarm Masterpiece Extra Dodge Hit Guard Feathers Halo LightFade Attach Chain Target Descent Embers Charge Gale Thunderhead Spark Sheathe Kill Victory".Split(' ');
        internal float mix=.7f;
        static readonly float[] gains={
            .17f,.34f,.21f,.35f,.42f,.4f,.34f,.48f,.38f,.14f,.17f,.72f,.15f,.19f,.14f,.19f,
            .18f,.12f,.18f,.11f,.31f,.21f,.32f,.14f,.09f,.18f,.21f,.12f,.18f,.18f,.34f};
        public void Cue(int id)
        {
            if(!soundOn || !cues[id] || Time.unscaledTime<lastSound[id])return;
            lastSound[id]=Time.unscaledTime+(id==20?.11f:.095f);
            artAudio.PlayOneShot(cues[id],mix*gains[id]);
        }

        internal SpriteRenderer Backdrop;
        Material previous;
        Vector3 waveCenter;
        float waveEnd,wingStart,wingEnd;
        MaterialPropertyBlock erodeBlock;
        void Erode(float amount)
        {
            if(!shaderOn || quality==0 || amount<=0)return;
            erodeBlock.SetFloat("_Erode",Mathf.Clamp01(amount));
            pool[cursor-1].SetPropertyBlock(erodeBlock);
        }
        void RestoreBackdrop()
        {
            if(Backdrop && Backdrop.sharedMaterial==materials[9])Backdrop.sharedMaterial=previous;
        }
        // Distort only the tiled forest sprite, without copying the camera or bending UI.
        void ShockFrame()
        {
            if(!Backdrop)return;
            if(quality!=2 || !shaderOn || clock>=waveEnd){RestoreBackdrop();return;}
            if(Backdrop.sharedMaterial!=materials[9]){
                previous=Backdrop.sharedMaterial;
                Backdrop.sharedMaterial=materials[9];
            }
            float progress=1-(waveEnd-clock)/.54f;
            materials[9].SetVector("_Wave",new Vector4(waveCenter.x,waveCenter.y,progress*3.6f,1-progress));
        }
    }
}
