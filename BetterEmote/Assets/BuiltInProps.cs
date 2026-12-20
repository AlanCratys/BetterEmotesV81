using System.Collections.Generic;
using GameNetcodeStuff;
using TMPro;
using UnityEngine;

namespace BetterEmote.Assets
{
    internal sealed class BuiltInProps : MonoBehaviour
    {
        Mesh mesh;
        Material board;
        Transform[] joints;
        readonly float[] lengths=new float[6];

        internal void Kick(Transform view, float phase)
        {
            for (int i=0;i<2;i++)
            {
                int side=2*i-1;
                float kick=Motion.Kick(side*Mathf.Sin(phase));
                int j=i*3;
                Vector3 hip=new Vector3(side*.20f,-.82f,.02f);
                Vector3 knee=hip+new Vector3(side*.04f,.22f-.08f*kick,.46f+.08f*kick).normalized*lengths[j];
                // Rotate the shin through the arc instead of shortening it mid-kick.
                var shin=Quaternion.AngleAxis(-15f-78f*kick,Vector3.right)*Vector3.down;
                Vector3 foot=knee+shin*lengths[j+1];
                Set(j,hip,knee);
                Set(j+1,knee,foot);
                Set(j+2,foot,foot+new Vector3(0,.06f+.14f*kick,.16f-.04f*kick));
            }
            void Set(int i,Vector3 a,Vector3 b)
            {
                var direction=(b-a).normalized;
                var forward=Vector3.Cross(Vector3.right,direction);
                joints[i].SetPositionAndRotation(view.position+view.rotation*a,view.rotation*Quaternion.LookRotation(forward,direction));
            }
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (board) Destroy(board);
        }

        internal static void Sign(PlayerControllerB player, Transform parent)
        {
            var go = new GameObject("Sign");
            go.transform.SetParent(parent, false);
            var own = go.AddComponent<BuiltInProps>();
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            var baseMat = player.thisPlayerModel?.sharedMaterial ?? player.thisPlayerModelLOD1?.sharedMaterial;
            if (baseMat != null)
            {
                own.board = new Material(baseMat);
                var mat = own.board;
                if (mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", Texture2D.whiteTexture);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1,.83f,.5f));
                renderer.sharedMaterial = mat;
            }
            own.mesh = new Mesh {name="Crew placard"};
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Box(float x, float y, float z, float w, float h, float d)
            {
                int start=vertices.Count;
                for (int i=0;i<8;i++)
                    vertices.Add(new Vector3(x+((i&1)-.5f)*w,y+(((i>>1)&1)-.5f)*h,z+((i>>2)-.5f)*d));
                foreach(int i in new[]{0,2,1,1,2,3,4,5,6,5,7,6,0,1,4,1,5,4,2,6,3,3,6,7,0,4,2,4,6,2,1,3,5,3,7,5})
                    triangles.Add(start+i);
            }
            Box(0,0,0,1.12f,.49f,.035f);
            Box(0,.25f,0,1.15f,.027f,.058f);
            Box(0,-.25f,0,1.15f,.027f,.058f);
            foreach(int side in new[]{-1,1}) Box(.46f*side,-.30f,0,.045f,.22f,.045f);
            own.mesh.SetVertices(vertices);
            own.mesh.SetTriangles(triangles,0);
            own.mesh.RecalculateNormals();
            filter.sharedMesh=own.mesh;
            var child=new GameObject("Text",typeof(RectTransform));

            child.transform.SetParent(go.transform,false);
            child.transform.localPosition=new Vector3(0,0,-.026f);
            var text=child.AddComponent<TextMeshPro>();
            text.font=BuiltInUI.FontAsset;
            text.rectTransform.sizeDelta=new Vector2(10.6f,4.4f);
            text.transform.localScale=Vector3.one*.1f;
            text.color=new Color(.035f,.02f,.015f);
            text.richText=false;
            text.alignment=TextAlignmentOptions.Center;
            text.enableAutoSizing=true;
            text.fontSizeMin=3;
            text.fontSizeMax=19;
            text.text="...";
        }

        // First-person legs use the same kick beat in camera space. No suit mesh is copied.
        internal static void Legs(PlayerControllerB p)
        {
            var go = new GameObject("LEGS");
            go.transform.SetParent(p.playerBodyAnimator.transform.parent,false);
            go.layer=p.thisPlayerModelArms.gameObject.layer;
            var own=go.AddComponent<BuiltInProps>();
            var skin=go.AddComponent<SkinnedMeshRenderer>();
            skin.enabled=false;
            var verts=new List<Vector3>();
            var weights=new List<BoneWeight>();
            var tris=new List<int>();
            var uv=new List<Vector2>();
            var bones=new List<Transform>();
            var binds=new List<Matrix4x4>();
            foreach(string side in new[]{"L","R"})
            {
                var hip=p.playerBodyAnimator.transform.Find("spine/thigh."+side);
                var knee=hip.Find("shin."+side);
                var foot=knee.Find("foot."+side);
                void Tube(Vector3 delta, float width, float depth, bool boot)
                {
                    int first=verts.Count, index=bones.Count;
                    var pivot=new GameObject("KickJoint").transform;
                    pivot.SetParent(go.transform,false);
                    bones.Add(pivot);
                    binds.Add(Matrix4x4.identity);
                    own.lengths[index]=delta.magnitude*go.transform.lossyScale.y;
                    delta=Vector3.up*delta.magnitude;
                    for(int j=0;j<5;j++)
                    {
                        float t=j*.25f;
                        float scale=j==0||j==4 ? .72f : j==3 ? .9f : 1;
                        for(int k=0;k<12;k++)
                        {
                            float a=k*Mathf.PI/6;
                            var offset=new Vector3(Mathf.Cos(a)*width,0,Mathf.Sin(a)*depth)*scale;
                            verts.Add(delta*t+offset);
                            weights.Add(new BoneWeight{boneIndex0=index,weight0=1});
                            uv.Add(boot ? new Vector2(.02f,.02f) : new Vector2(.43f+k*.002f,.45f+t*.05f));
                            if(j==0) continue;
                            int u=first+(j-1)*12+k, v=first+(j-1)*12+(k+1)%12;
                            tris.AddRange(new[]{u,u+12,v,v,u+12,v+12});
                        }
                    }
                }
                Tube(knee.localPosition,.113f,.12f,false);
                Tube(foot.localPosition,.098f,.11f,false);
                Tube(new Vector3(0,.26f,0),.104f,.10f,true);
            }
            own.mesh=new Mesh{name="Kick boots",vertices=verts.ToArray(),uv=uv.ToArray(),triangles=tris.ToArray(),
                boneWeights=weights.ToArray(),bindposes=binds.ToArray()};
            own.mesh.RecalculateNormals();
            skin.sharedMesh=own.mesh;
            own.joints=bones.ToArray();
            skin.bones=own.joints;
            skin.rootBone=go.transform;
            skin.localBounds=new Bounds(Vector3.zero,Vector3.one*5);
            skin.sharedMaterial=p.thisPlayerModel?.sharedMaterial ?? p.thisPlayerModelLOD1?.sharedMaterial;
        }
    }
}
