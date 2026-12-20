using System.Collections.Generic;
using BetterEmote.AssetScripts;
using GameNetcodeStuff;
using UnityEngine;

namespace BetterEmote.Assets
{
    // Pose only the rendered skeleton, after the game evaluates its animation graph.
    [DefaultExecutionOrder(8000)]
    internal sealed class ProceduralEmoteRig : MonoBehaviour
    {
        sealed class Limb
        {
            public Transform a,b,end,shoulder,thumb,thumbTip;
            public readonly Transform[] fingers = new Transform[4], tips = new Transform[4];
            public Limb(Transform root, string side, bool leg)
            {
                a = root.Find(leg ? "thigh."+side : "shoulder."+side+"/arm."+side+"_upper");
                b = a?.Find(leg ? "shin."+side : "arm."+side+"_lower");
                end = b?.Find((leg ? "foot." : "hand.")+side);
                if (leg || !end) return;
                shoulder=a.parent;
                thumb=end.Find("finger1."+side);
                thumbTip=thumb?.Find("finger1."+side+".001");
                for (int i=0;i<4;i++)
                {
                    string name="finger"+(i+2)+"."+side;
                    fingers[i]=end.Find(name);
                    tips[i]=fingers[i]?.Find(name+".001");
                }
            }

            // Two-segment analytic IK, with a pole vector to choose the elbow/knee side.
            public void Reach(Vector3 goal, Vector3 pole, float blend)
            {
                if(!end) return;
                Vector3 start=a.position, diff=goal-start;
                float l=(b.position-start).magnitude, r=(end.position-b.position).magnitude;
                if (l<.001f || r<.001f || diff.sqrMagnitude<.0001f) return;
                float d=Mathf.Clamp(diff.magnitude,Mathf.Abs(l-r)+.001f,l+r-.001f);
                float x=(d*d+l*l-r*r)/(2*d);
                Vector3 axis=diff.normalized;
                Vector3 joint=axis*x+Vector3.ProjectOnPlane(pole,axis).normalized*Mathf.Sqrt(Mathf.Max(0,l*l-x*x));
                Turn(a,b,joint,blend);
                Turn(b,end,start+axis*d-b.position,blend);
            }

            // Deterministic twist-free two-bone leg IK: V81 thigh/shin bones align +Y along bone,
            // +X along character right (knee hinge), and -Z toward the front of the knee.
            public void ReachLeg(Vector3 goal, Vector3 pole, float blend)
            {
                if(!end) return;
                Vector3 start=a.position, diff=goal-start;
                float l=(b.position-start).magnitude, r=(end.position-b.position).magnitude;
                if (l<.001f || r<.001f || diff.sqrMagnitude<.0001f) return;
                float d=Mathf.Clamp(diff.magnitude,Mathf.Abs(l-r)+.001f,l+r-.001f);
                float x=(d*d+l*l-r*r)/(2f*d);
                Vector3 axis=diff.normalized;
                Vector3 bend=Vector3.ProjectOnPlane(pole,axis);
                if (bend.sqrMagnitude<1e-6f) bend=Vector3.Cross(axis,a.right);
                bend.Normalize();
                Vector3 hinge=Vector3.Cross(bend,axis).normalized;
                float h=Mathf.Sqrt(Mathf.Max(0f,l*l-x*x));
                Vector3 thighDir=(axis*x+bend*h).normalized;
                Vector3 shinDir=(axis*(d-x)-bend*h).normalized;
                a.rotation=Quaternion.Slerp(a.rotation,Quaternion.LookRotation(Vector3.Cross(hinge,thighDir),thighDir),blend);
                b.rotation=Quaternion.Slerp(b.rotation,Quaternion.LookRotation(Vector3.Cross(hinge,shinDir),shinDir),blend);
            }

            static void Turn(Transform bone,Transform child,Vector3 aim,float blend)
            {
                var turn=Quaternion.FromToRotation(child.position-bone.position,aim);
                bone.rotation=Quaternion.Slerp(Quaternion.identity,turn,blend)*bone.rotation;
            }

            public void Hand(Vector3 up,Vector3 back,int straight,int side,float blend)
            {
                if(!end) return;
                end.rotation=Quaternion.Slerp(end.rotation,Quaternion.LookRotation(back,up),blend);
                bool spread=straight==4;
                if(thumb) thumb.localRotation=Quaternion.Slerp(thumb.localRotation,
                    Quaternion.Euler(spread ? -18 : -52,side*24,side*(spread ? -34 : 24)),blend);
                if(thumbTip) thumbTip.localRotation=Quaternion.Slerp(thumbTip.localRotation,
                    Quaternion.Euler(spread ? -8 : -38,0,0),blend);
                for (int i=0;i<4;i++)
                {
                    bool open=straight==4 || i==straight;
                    if(fingers[i]) fingers[i].localRotation=Quaternion.Slerp(fingers[i].localRotation,
                        Quaternion.Euler(open ? -4 : -78,0,0),blend);
                    if(tips[i]) tips[i].localRotation=Quaternion.Slerp(tips[i].localRotation,
                        Quaternion.Euler(open ? -3 : -83,0,0),blend);
                }
            }
        }

        struct Joint
        {
            internal Transform bone;
            internal Quaternion before,after;
        }
        Joint[] joints;
        readonly Limb[] arms=new Limb[2], sleeves=new Limb[2], legs=new Limb[2];
        Transform pelvis,lumbar,thorax,chest,neck,sign;
        PlayerControllerB player;
        CustomAudioAnimationEvent sounds;
        BuiltInProps boots;
        int action,lastBeat;
        float since;
        bool first,posed;
        Vector3 origin,offset;

        internal static ProceduralEmoteRig Play(PlayerControllerB p,int id,bool local,Transform prop)
        {
            var go=p.playerBodyAnimator.gameObject;
            var rig=go.GetComponent<ProceduralEmoteRig>() ?? go.AddComponent<ProceduralEmoteRig>();
            if(!rig.player || rig.first!=local) rig.Bind(p,local);
            if (rig.action!=id && !(id==1010 && rig.action==10))
            {
                rig.since=Time.time;
                rig.lastBeat=-1;
            }
            if (local && id==9 && !rig.boots)
                rig.boots=p.transform.Find("ScavengerModel/LEGS")?.GetComponent<BuiltInProps>();
            rig.action=id;
            rig.sign=prop;
            if(id==4 || id==1004) AssetProvider.PrepareClaps();
            rig.enabled=true;
            return rig;
        }

        void Bind(PlayerControllerB p,bool local)
        {
            player=p;
            first=local;
            pelvis=transform.Find("spine");
            lumbar=pelvis?.Find("spine.001");
            thorax=lumbar?.Find("spine.002");
            chest=thorax?.Find("spine.003");
            if(!chest) { pelvis=null; joints=System.Array.Empty<Joint>(); return; }
            neck=chest.Find("spine.004");
            sounds=GetComponent<CustomAudioAnimationEvent>();
            var list=new List<Joint>(64);
            void Track(Transform t) { if(t) list.Add(new Joint{bone=t}); }
            void Add(Limb l)
            {
                Track(l.shoulder); Track(l.thumb); Track(l.thumbTip);
                Track(l.a); Track(l.b); Track(l.end);
                foreach(var t in l.fingers) Track(t);
                foreach(var t in l.tips) Track(t);
            }
            Track(pelvis);Track(lumbar);Track(thorax);Track(chest);Track(neck);
            for(int i=0;i<2;i++)
            {
                string side=i==0 ? "L" : "R";
                Add(arms[i]=new Limb(chest,side,false));
                Add(legs[i]=new Limb(pelvis,side,true));
                if(local && p.playerModelArmsMetarig && p.playerModelArmsMetarig!=transform)
                {
                    var upper=p.playerModelArmsMetarig.Find("spine.003");
                    if(upper) Add(sleeves[i]=new Limb(upper,side,false));
                }
            }
            joints=list.ToArray();
        }

        // Undo only our last write. An animator or another mod may already have supplied a new pose.
        void Update()
        {
            if(!posed) return;
            for(int i=0;i<joints.Length;i++)
            {
                ref Joint j=ref joints[i];
                if(j.bone && j.bone.localRotation==j.after) j.bone.localRotation=j.before;
            }
            if(pelvis && pelvis.localPosition==offset) pelvis.localPosition=origin;
            posed=false;
        }

        void OnDisable() { Update(); action=0; sign=null; }

        void LateUpdate()
        {
            if(!player || action==0 || !pelvis) return;
            float t=Time.time-since, mix=Motion.Blend(t);
            var root=player.transform;
            float beat=t*(action==1004 ? 3 : action==4 ? 1.7f : 2.45f);
            float phase=beat*Mathf.PI, bounce=Mathf.Sin(phase), wave=Mathf.Sin(t*3.4f);
            for(int i=0;i<joints.Length;i++)
                if(joints[i].bone) joints[i].before=joints[i].bone.localRotation;
            origin=pelvis.localPosition;
            posed=true;
            if(action is 6 or 7 or 9)
            {
                float drop=action==9 ? .61f-.055f*Mathf.Cos(2*phase) :
                    action==7 ? .21f+.105f*Mathf.Sin(phase*2) : .09f+.055f*Mathf.Cos(2*phase);
                pelvis.position+=root.TransformVector(new Vector3(
                    action==9 ? -.055f*bounce : .055f*bounce,
                    -drop,
                    action==9 ? .02f : action==7 ? -.18f+.09f*Mathf.Cos(2*phase) : 0))*mix;
                float pitch=(action==7 ? 48 : action==6 ? 14 : 6)*mix;
                float twist=8*bounce*mix;
                lumbar.localRotation*=Quaternion.Euler(pitch*.3f,twist*.2f,0);
                thorax.localRotation*=Quaternion.Euler(pitch*.4f,twist*.35f,0);
                chest.localRotation*=Quaternion.Euler(pitch*.3f,twist*.45f,0);
                for(int i=0;i<2;i++)
                {
                    int side=2*i-1;
                    var leg=legs[i];
                    if(!leg.end) continue;
                    if(action==9)
                    {
                        float kick=Motion.Kick(bounce*side);
                        float lift=.36f*kick;
                        float forward=-.09f+1.04f*kick;
                        var restGoal=root.TransformPoint(side*.24f,.09f,-.10f);
                        var targetGoal=root.TransformPoint(side*(.21f+.02f*kick),.09f+lift,forward);
                        var goal=Vector3.Lerp(restGoal,targetGoal,mix);
                        var axis=(goal-leg.a.position).normalized;
                        var pole=Vector3.Cross(axis,root.right).normalized+root.right*(side*.24f*(1-kick));
                        leg.ReachLeg(goal,pole,mix);
                        var shin=root.InverseTransformDirection(leg.end.position-leg.b.position);
                        float footPitch=Mathf.Lerp(53f,Motion.KickFootPitch(Mathf.Atan2(shin.z,-shin.y)*Mathf.Rad2Deg),mix);
                        leg.end.rotation=Quaternion.Slerp(leg.end.rotation,
                            root.rotation*Quaternion.Euler(footPitch,180,180),mix);
                    }
                    else
                    {
                        float kick=Mathf.Max(0,bounce*side);
                        float lift=action==6 ? .22f*kick : 0;
                        float forward=action==6 ? .38f*side*bounce : -.1f;
                        var restGoal=root.TransformPoint(side*.24f,.09f,-.10f);
                        var targetGoal=root.TransformPoint(side*(action==7 ? .4f : .24f),.10f+lift,forward);
                        var goal=Vector3.Lerp(restGoal,targetGoal,mix);
                        var pole=root.TransformDirection(side*.38f,0,1);
                        leg.ReachLeg(goal,pole,mix);
                        float footPitch=53-lift*60;
                        leg.end.rotation=Quaternion.Slerp(leg.end.rotation,
                            root.rotation*Quaternion.Euler(footPitch,180,180),mix);
                    }
                }
            }
            if(action==5 && neck) neck.localRotation*=Quaternion.Euler(19*mix,7*wave*mix,0);
            for(int i=0;i<2;i++)
            {
                PoseArm(arms[i],root,i*2-1,false,bounce,wave,phase,mix);
                if(first && sleeves[i]!=null)
                    PoseArm(sleeves[i],player.gameplayCamera.transform,i*2-1,true,bounce,wave,phase,mix);
            }
            if(first && action==9 && boots) boots.Kick(player.gameplayCamera.transform,phase);
            if(sign && action is 10 or 1010)
            {
                var basis=first ? player.gameplayCamera.transform : root;
                sign.position=basis.TransformPoint(0,first ? -.145f : 1.65f,first ? .79f : .58f);
                sign.rotation=basis.rotation*Quaternion.Euler(first ? -9 : 0,first ? 0 : 180,0);
                sign.localScale=Vector3.one*((first ? .64f : 1f)/sign.parent.lossyScale.x);
            }
            offset=pelvis.localPosition;
            for(int i=0;i<joints.Length;i++)
                if(joints[i].bone) joints[i].after=joints[i].bone.localRotation;
            int hit=Mathf.FloorToInt(beat+.5f);
            if(sounds && hit!=lastBeat && hit>0)
            {
                if(action is 4 or 1004) sounds.PlayClapSound();
                if(action==6 && first) sounds.PlayFootstepSound();
            }
            lastBeat=hit;
        }

        void PoseArm(Limb limb,Transform basis,int side,bool view,float step,float wave,float phase,float mix)
        {
            float x=.3f,y=1.88f,z=.56f;
            int fingers=-1;
            Vector3 up=Vector3.up, back=Vector3.forward;
            switch(action)
            {
                case 3: case 1003:
                    if(side<0 && action==3) return;
                    fingers=1; x=view ? .14f : .235f; y=1.99f+.026f*wave; z=.51f+.035f*wave;
                    break;
                case 4: case 1004:
                    fingers=4; x=.045f+.32f*(1+Mathf.Cos(phase*2))*.5f;
                    y=1.92f+.022f*wave; z=.54f;
                    up=new Vector3(0,1,.42f);back=Vector3.right*side;
                    break;
                case 5:
                    fingers=0;x=.21f+.034f*wave;y=1.77f;z=.43f;
                    up=new Vector3(-side,.15f,0);back=Vector3.forward;
                    break;
                case 6:
                    x=.24f+.16f*Mathf.Cos(phase);y=1.72f+.43f*step*side;z=.42f+.14f*step*side;
                    fingers=4;up=new Vector3(0,.4f,1);back=Vector3.right*side;
                    break;
                case 7:
                    x=.4f;y=1.03f+.07f*Mathf.Sin(phase*2);z=.32f;
                    fingers=4;up=Vector3.down;
                    break;
                case 8:
                    if(side<0) return;
                    x=view ? .34f : .32f;y=view ? 2.37f : 2.34f;z=view ? .45f : .21f;
                    fingers=4;up=new Vector3(-1,.2f,0);back=Vector3.forward;
                    break;
                case 9:
                    x=-.19f;y=1.15f+.05f*side+.055f*Mathf.Cos(2*phase);z=.34f;
                    up=new Vector3(-side,0,0);
                    break;
                case 10: case 1010:
                    x=view ? .26f : .46f;y=1.31f;z=view ? .66f : .56f;
                    break;
            }
            if(view)
            {
                y=action switch
                {
                    5 => -.155f+.02f*wave,
                    7 => -.15f+.055f*Mathf.Sin(phase*2),
                    9 => -.295f+.04f*side+.015f*wave,
                    10 or 1010 => -.31f,
                    _ => Mathf.Max(-.32f,y-2.22f)
                };
                if(action==7) x=.265f;
                if(action==9) x=-.075f;
                if(action==5) x=.235f+.034f*wave;
                z=Mathf.Max(.5f,z);
            }
            // Protract the clavicle before solving the elbow for cross-body targets.
            if(limb.shoulder && action is 4 or 1004 or 9 or 5)
            {
                float reach=action==9 ? 18 : action==5 ? 9 : 12*(1-Mathf.Clamp01(x/.365f));
                limb.shoulder.rotation=Quaternion.AngleAxis(-side*reach*mix,basis.up)*limb.shoulder.rotation;
            }
            limb.Reach(basis.TransformPoint(x*side,y,z),basis.TransformDirection(.65f*side,-1,-.4f),mix);
            limb.Hand(basis.TransformDirection(up),basis.TransformDirection(back),fingers,side,mix);
        }
    }
}
