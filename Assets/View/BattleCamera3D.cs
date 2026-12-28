using UnityEngine;

namespace GeneGearView
{
    // Move along the sight line to keep the terrain point under the cursor fixed.
    // The logical board, the simulation clock and the original framing never move.
    public sealed partial class BoardView3D
    {
        const float MaxClose=.54f, PulseTime=.215f;
        float close, targetClose, impulse;
        Vector3 framing, targetFraming;
        double lastCore;
        public float Magnification => 1f/(1f-close);
        public bool MovingCamera => close!=targetClose || framing!=targetFraming;

        static Vector3 Ground(Camera camera,Vector2 screen)
        {
            Ray ray=camera.ScreenPointToRay(screen);
            return ray.GetPoint(-ray.origin.y/Mathf.Min(-.01f,ray.direction.y));
        }

        Vector3 Limit(Vector3 offset,float amount)
        {
            float x=(sim.Cols*.58f+.8f)*amount, z=(sim.Rows*.55f+.6f)*amount;
            return new Vector3(Mathf.Clamp(offset.x,-x,x),0,Mathf.Clamp(offset.z,-z,z));
        }

        public void ZoomAt(Vector2 screen,float steps)
        {
            var camera=Camera.main;
            if (!camera || IsExpanding || steps==0) return;
            float next=Mathf.Clamp(targetClose+.09f*steps,0,MaxClose);
            // Rebase on the actual (interpolated) camera each time the anchor changes.
            BattleCameraPose(out var full,out var rotation);
            var forward=rotation*Vector3.forward;
            var focus=full-forward*(full.y/forward.y);
            Vector3 delta=Ground(camera,screen)-(focus+framing);
            targetFraming=Limit(framing+delta*((next-close)/(1-close)),next);
            targetClose=next;
        }

        public void DragView(Vector2 previous,Vector2 pointer)
        {
            var camera=Camera.main;
            if (!camera || IsExpanding || targetClose<=0) return;
            Vector3 shift=Ground(camera,previous)-Ground(camera,pointer);
            framing=Limit(framing+shift,close);
            targetFraming=Limit(targetFraming+shift,targetClose);
        }

        public void FitView(bool immediate=false)
        {
            targetClose=0;
            targetFraming=Vector3.zero;
            if (immediate)
            {
                framing=Vector3.zero;
                close=impulse=0;
                lastCore=sim.Core;
            }
        }

        public void UpdateView(float dt,bool hold)
        {
            if (IsExpanding) return;
            if (PresentationOptions.Shake && sim.Core<lastCore && !hold) impulse=PulseTime;
            lastCore=sim.Core;
            if (hold) return;
            if (impulse==0 && close==0 && !MovingCamera) return;
            float weight=1-Mathf.Exp(-17*dt);
            close=Mathf.Lerp(close,targetClose,weight);
            framing=Vector3.Lerp(framing,targetFraming,weight);
            if (Mathf.Abs(close-targetClose)<.0001f) close=targetClose;
            if ((framing-targetFraming).sqrMagnitude<.000001f) framing=targetFraming;
            impulse=PresentationOptions.Shake ? Mathf.Max(0,impulse-dt) : 0;
            FrameCamera();
        }

        void ApplyView(ref Vector3 pos,Quaternion rot)
        {
            var forward=rot*Vector3.forward;
            pos+=framing-forward*(pos.y/forward.y*close);
            if (impulse<=0) return;
            float t=1-impulse/PulseTime;
            float strength=pos.y*.0045f*(1-t)*(1-t);
            pos+=rot*new Vector3(Mathf.Sin(t*17)*strength,Mathf.Sin(t*22)*strength*.62f,0);
        }
    }
}
