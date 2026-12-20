using GameNetcodeStuff;
using System;
using UnityEngine;
using BetterEmote.Utils;

namespace BetterEmote.AssetScripts
{
    internal class LocalPlayer
    {

        public static GameObject LegsPrefab;
        public static GameObject SignPrefab;
        public static GameObject SignUIPrefab;
        public static Transform freeArmsTarget;
        public static Transform lockedArmsTarget;
        private static Transform legsMesh;

        public static SignUI CustomSignInputField;

        private static PlayerControllerB armsOwner;
        internal static void PrepareArms(PlayerControllerB player)
        {
            if (armsOwner == player && freeArmsTarget != null) return;
            var target = player.localArmsRotationTarget;
            if (target == null || target.parent == null) return;
            armsOwner = player;
            lockedArmsTarget = target;
            freeArmsTarget = UnityEngine.Object.Instantiate(target, target.parent.parent);
        }

        public static void SpawnSign(PlayerControllerB player)
        {
            Plugin.Debug("SpawnSign()");
            try
            {
                GameObject signObject = UnityEngine.Object.Instantiate(SignPrefab, player.transform.Find("ScavengerModel").transform.Find("metarig").transform);
                if (signObject != null)
                {
                    Plugin.Debug("Sign object not null");
                    signObject.name = "Sign";
                    var renderer = signObject.GetComponent<MeshRenderer>();
                    if (renderer != null) renderer.enabled = false;
                    signObject.transform.Find("Text")?.gameObject.SetActive(false);
                    signObject.transform.SetSiblingIndex(6);
                    signObject.transform.localPosition = new Vector3(0.029f, -0.45f, 1.3217f);
                    signObject.transform.localRotation = Quaternion.Euler(65.556f, 180f, 180f);
                }
            }
            catch (Exception e)
            {
                Plugin.Debug($"Unable to spawn sign: {e.Message}");
            }
        }

        public static void SpawnLegs(PlayerControllerB player)
        {
            Plugin.Debug("SpawnLegs()");
            try
            {
                GameObject legsObject = UnityEngine.Object.Instantiate(LegsPrefab, player.playerBodyAnimator.transform.parent.transform);
                legsMesh = legsObject.transform.Find("Mesh");
                legsMesh.name = "LEGS";
                var legRenderer = legsMesh.GetComponent<SkinnedMeshRenderer>();
                if (legRenderer != null) legRenderer.enabled = false;
                legsMesh.transform.parent = player.playerBodyAnimator?.transform?.parent;
                GameObject legsArmature = legsObject.transform?.Find("Armature")?.gameObject;
                if (legsArmature != null)
                {
                    legsArmature.name = "FistPersonLegs";
                    legsArmature.transform.parent = player.playerBodyAnimator?.transform;
                    legsArmature.transform.position = new Vector3(0f, 0.197f, 0f);
                    legsArmature.transform.localScale = new Vector3(13.99568f, 13.99568f, 13.99568f);
                }
                UnityEngine.Object.Destroy(legsObject);
            }
            catch (Exception e)
            {
                Plugin.Debug($"Unable to spawn legs: {e.Message}");
            }
        }
        public static void UpdateLegsMaterial(PlayerControllerB player, SkinnedMeshRenderer target = null)
        {
            Plugin.Debug("UpdateLegsMaterial()");
            SkinnedMeshRenderer renderer = target != null ? target : legsMesh?.GetComponent<SkinnedMeshRenderer>();
            if (renderer == null)
                return;
            Material newMaterial = player.thisPlayerModel?.sharedMaterial
                ?? player.thisPlayerModelLOD1?.sharedMaterial
                ?? player.playerBodyAnimator?.transform?.parent?.transform?.Find("LOD1")?.gameObject?.GetComponent<SkinnedMeshRenderer>()?.sharedMaterial;
            if (newMaterial == null)
                return;
            renderer.sharedMaterial = newMaterial;
        }
    }
}
