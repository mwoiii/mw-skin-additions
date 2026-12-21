using HG;
using RoR2;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static RoR2.AimAnimator;

namespace MwSkinAdditions {
    public class ExpressionController : MwBaseComponent {

        private EventSubOptions options;

        // dumb
        private CharacterBody cachedCharacterBody;

        public CharacterBody characterBody {
            get {
                if (cachedCharacterBody != null) {
                    return cachedCharacterBody;
                }
                cachedCharacterBody = GetComponent<CharacterBody>();
                return cachedCharacterBody;
            }
        }

        private Dictionary<string, SkinnedMeshRenderer> cachedRenderers = new Dictionary<string, SkinnedMeshRenderer>();

        private Dictionary<BlendShape, int> cachedBlendShapes = new Dictionary<BlendShape, int>();

        private Dictionary<int, ExpressionState> featureStates = new Dictionary<int, ExpressionState>();

        private Dictionary<int, bool> featureActive = new Dictionary<int, bool>();

        public bool inDeathState;

        private float blinkInterval;

        private float blinkStopwatch;

        private bool doubleBlink;

        private int blinkStoppers;

        private ExpressionState[] talkStates;

        private AimAnimator aimAnimator;

        private float pitchMult;

        private float yawMult;

        private AimAngles eyesVelocity;

        private AimAngles eyesAngle;

        public override DeletionContext deletionContext => DeletionContext.BeforeSkinChanged;

        private class ExpressionState {
            public Coroutine coroutine;
            public BlendShapeAnimation animation;
            public SkinnedMeshRenderer skinnedMeshRenderer;
            public bool finished;
        }

        ExpressionController() {
            blinkInterval = Random.Range(0f, 5f);
        }

        public override void Init(EventSub eventSub) {
            options = eventSub?.options;
            eventSub.Death += (GameObject body) => { inDeathState = true; };
        }

        private void Start() {
            if (options.gazeData != null && SkinEvents.GetModelFromEventBody(gameObject).AsValidOrNull()?.TryGetComponent(out aimAnimator) == true) {
                var highestPitch = Mathf.Max(Mathf.Abs(aimAnimator.pitchRangeMin), Mathf.Abs(aimAnimator.pitchRangeMax));
                pitchMult = (highestPitch != 0f ? 1f / highestPitch : 0f);
                var highestYaw = Mathf.Max(Mathf.Abs(aimAnimator.yawRangeMin), Mathf.Abs(aimAnimator.yawRangeMax));
                yawMult = (highestYaw != 0f ? 1f / highestYaw : 0f);
            }

            if (options.talkingAnimations != null) {
                talkStates = new ExpressionState[options.talkingAnimations.Length];
                for (int i = 0; i < options.talkingAnimations.Length; i++) {
                    talkStates[i] = new ExpressionState() {
                        animation = options.talkingAnimations[i],
                        skinnedMeshRenderer = GetSkinnedMeshRenderer(options.talkingAnimations[i].meshName),
                    };
                }
            }
        }

        public void TryPlayAnimation(BlendShapeAnimation animation) {
            SkinnedMeshRenderer renderer = GetSkinnedMeshRenderer(animation.meshName);

            if (renderer) {
                TrySetExpressionRoutine(animation, renderer);
            }
        }

        private SkinnedMeshRenderer GetSkinnedMeshRenderer(string meshName) {
            if (cachedRenderers.ContainsKey(meshName)) {
                var cachedRenderer = cachedRenderers[meshName];
                if (cachedRenderer) {
                    return cachedRenderer;
                }
            }

            SkinnedMeshRenderer renderer = null;
            GameObject model = SkinEvents.GetModelFromEventBody(gameObject);
            if (model) {
                Transform mesh = model.transform.Find(meshName);
                if (mesh) {
                    renderer = mesh.GetComponent<SkinnedMeshRenderer>();
                }
            }
            cachedRenderers[meshName] = renderer;
            return renderer;
        }

        private void TrySetExpressionRoutine(BlendShapeAnimation animation, SkinnedMeshRenderer renderer) {
            ExpressionState currentExpressionState = GetFeatureState(animation.feature);

            if (currentExpressionState != null && animation.priority > currentExpressionState.animation.priority) {
                CancelExpressionSmooth(currentExpressionState);
            }

            if (GetFeatureActive(animation.feature) == false) {
                ExpressionState expressionState = new ExpressionState {
                    animation = animation,
                    skinnedMeshRenderer = renderer,
                };
                expressionState.coroutine = StartCoroutine(ExpressionRoutine(animation, renderer, expressionState));
                featureStates[animation.feature] = expressionState;

                if (animation.blockBlinking) {
                    blinkStoppers += 1;
                }
            }
        }

        private bool TrySetTalkExpression(ExpressionState talkState) {
            var currentExpressionState = GetFeatureState(talkState.animation.feature);

            if (currentExpressionState == talkState) {
                return true;
            }

            if (currentExpressionState == null || (currentExpressionState != null && talkState.animation.priority > currentExpressionState.animation.priority)) {
                if (currentExpressionState != null) {
                    CancelExpressionInstant(currentExpressionState);
                }
                featureStates[talkState.animation.feature] = talkState;

                if (talkState.animation.blockBlinking) {
                    blinkStoppers += 1;
                }
                return true;
            }

            return false;
        }

        private IEnumerator ExpressionRoutine(BlendShapeAnimation animation, SkinnedMeshRenderer renderer, ExpressionState expressionState) {

            float stopwatch = 0f;

            featureActive[animation.feature] = true;

            int index = GetBlendShapeIndex(animation, renderer);

            while (stopwatch < animation.fadeInDuration) {
                stopwatch += Time.deltaTime;
                renderer.SafeSetBlendShapeWeight(index, Mathf.Lerp(0f, 100f, stopwatch / animation.fadeInDuration));
                yield return null;
            }

            renderer.SafeSetBlendShapeWeight(index, 100f);

            yield return new WaitForSeconds(animation.holdDuration);
            stopwatch = 0;

            while (stopwatch < animation.fadeOutDuration) {
                stopwatch += Time.deltaTime;
                renderer.SafeSetBlendShapeWeight(index, Mathf.Lerp(100f, 0f, stopwatch / animation.fadeOutDuration));
                yield return null;
            }

            renderer.SafeSetBlendShapeWeight(index, 0f);
            featureActive[animation.feature] = false;
            if (animation.blockBlinking) {
                blinkStoppers -= 1;
            }

            expressionState.finished = true;
        }

        public void CancelCurrentExpressionsSmooth() {
            foreach (ExpressionState expressionState in featureStates.Values) {
                if (expressionState != null) {
                    CancelExpressionSmooth(expressionState);
                }
            }
        }

        public void CancelCurrentExpressionsInstant() {
            foreach (ExpressionState expressionState in featureStates.Values) {
                if (expressionState != null) {
                    CancelExpressionInstant(expressionState);
                }
            }
        }

        public void HaltCurrentExpressions() {
            foreach (ExpressionState expressionState in featureStates.Values) {
                if (expressionState != null) {
                    HaltExpression(expressionState);
                }
            }
        }

        private void CancelExpressionSmooth(ExpressionState expressionState) {
            HaltExpression(expressionState);
            StartCoroutine(BlendToZero(expressionState));
        }

        private void CancelExpressionInstant(ExpressionState expressionState) {
            HaltExpression(expressionState);
            int index = GetBlendShapeIndex(expressionState.animation, expressionState.skinnedMeshRenderer);
            expressionState.skinnedMeshRenderer.SafeSetBlendShapeWeight(index, 0f);
        }

        private void HaltExpression(ExpressionState expressionState) {
            if (expressionState.coroutine != null) {
                StopCoroutine(expressionState.coroutine);
            }
            featureActive[expressionState.animation.feature] = false;
            if (!expressionState.finished && expressionState.animation.blockBlinking) {
                blinkStoppers -= 1;
                expressionState.finished = true;
            }
        }

        private IEnumerator BlendToZero(ExpressionState expressionState) {
            int index = GetBlendShapeIndex(expressionState.animation, expressionState.skinnedMeshRenderer);

            float startWeight = expressionState.skinnedMeshRenderer.GetBlendShapeWeight(index);

            float stopwatch = 0f;

            while (stopwatch < expressionState.animation.fadeOutDuration) {
                stopwatch += Time.deltaTime;
                expressionState.skinnedMeshRenderer.SafeSetBlendShapeWeight(index, Mathf.Lerp(startWeight, 0f, stopwatch / expressionState.animation.fadeOutDuration));
                yield return null;
            }
        }

        private ExpressionState GetFeatureState(int feature) {
            if (featureStates.ContainsKey(feature)) {
                return featureStates[feature];
            }
            return null;
        }

        private bool GetFeatureActive(int feature) {
            if (featureActive.ContainsKey(feature)) {
                return featureActive[feature];
            }
            return false;
        }

        private int GetBlendShapeIndex(BlendShape blendShape, SkinnedMeshRenderer skinnedMeshRenderer) {
            if (cachedBlendShapes.ContainsKey(blendShape)) {
                return cachedBlendShapes[blendShape];
            }
            int index = skinnedMeshRenderer.sharedMesh.GetBlendShapeIndex(blendShape.blendShapeName);
            cachedBlendShapes[blendShape] = index;
            return index;
        }

        private void Update() {
            if (options.gazeData != null && aimAnimator) {
                GazeUpdate();
            }

            if (options.talkingAnimations != null) {
                TalkUpdate();
            }

            if (options.blinkAnimations != null && blinkStoppers <= 0) {
                BlinkUpdate();
            }

            if (options.conditionalIdleAnimations != null) {
                IdleUpdate();
            }
        }

        private void GazeUpdate() {
            // code mostly copied from aimAnimator's ApproachDesiredAngles
            AimAngles aimAngles;
            float maxSpeed;
            if (aimAnimator.shouldGiveup) {
                aimAngles = new AimAngles {
                    pitch = 0f,
                    yaw = 0f
                };
                maxSpeed = options.gazeData.lookReturnSpeed;
            } else {
                aimAngles = aimAnimator.clampedLocalAnglesToAimVector;
                maxSpeed = options.gazeData.lookActiveSpeed;
            }

            eyesAngle = new AimAngles {
                pitch = Mathf.SmoothDampAngle(eyesAngle.pitch, aimAngles.pitch, ref eyesVelocity.pitch, options.gazeData.eyesSmoothTime, maxSpeed),
                yaw = !aimAnimator.fullYaw ?
                    Mathf.SmoothDamp(eyesAngle.yaw, aimAngles.yaw, ref eyesVelocity.yaw, options.gazeData.eyesSmoothTime, maxSpeed) :
                    NormalizeAngle(Mathf.SmoothDampAngle(eyesAngle.yaw, aimAngles.yaw, ref eyesVelocity.yaw, options.gazeData.eyesSmoothTime, maxSpeed))
            };
            if (float.IsNaN(eyesAngle.pitch)) {
                eyesAngle.pitch = 0f;
            }
            if (float.IsNaN(eyesAngle.yaw)) {
                eyesAngle.yaw = 0f;
            }

            // -ve pitch: up
            // -ve yaw: left
            var pitchNorm = eyesAngle.pitch * pitchMult;
            var yawNorm = eyesAngle.yaw * yawMult;

            var sum = Mathf.Abs(pitchNorm) + Mathf.Abs(yawNorm);
            if (Mathf.Approximately(sum, 0f)) {
                sum = 1f;
            }

            var pitchWeight = pitchNorm * (pitchNorm / sum) * 100f;
            var yawWeight = yawNorm * (yawNorm / sum) * 100f;

            SetAllToWeight(options.gazeData.up, pitchNorm < 0f ? pitchWeight : 0f);
            SetAllToWeight(options.gazeData.down, pitchNorm > 0f ? pitchWeight : 0f);
            SetAllToWeight(options.gazeData.left, yawNorm < 0f ? yawWeight : 0f);
            SetAllToWeight(options.gazeData.right, yawNorm > 0f ? yawWeight : 0f);
        }

        private void SetAllToWeight(BlendShape[] blendShapes, float weight) {
            if (blendShapes == null) {
                return;
            }
            foreach (var blendShape in blendShapes) {
                if (blendShape == null) {
                    continue;
                }
                var renderer = GetSkinnedMeshRenderer(blendShape.meshName);
                renderer.SetBlendShapeWeight(GetBlendShapeIndex(blendShape, renderer), weight);
                //Log.Info($"Set {blendShape.blendShapeName} to weight {weight}");
            }
        }

        private void TalkUpdate() {
            for (int i = 0; i < options.talkingAnimations.Length; i++) {
                var talkState = talkStates[i];
                var talkAnim = talkState.animation as TalkBlendShapeAnimation;
                var type = (int)AkQueryRTPCValue.RTPCValue_GameObject;
                var result = AkSoundEngine.GetRTPCValue(talkAnim.meterRTPCName, gameObject, (uint)AkQueryRTPCValue.RTPCValue_PlayingID, out var dBFS, ref type);
                int index = GetBlendShapeIndex(talkAnim, talkState.skinnedMeshRenderer);
                var weight = 0f;
                if (result == AKRESULT.AK_Success && dBFS > talkAnim.minDBFS && dBFS != 0f && TrySetTalkExpression(talkState)) { // 0 is default (?)
                    weight = Mathf.InverseLerp(talkAnim.minDBFS, talkAnim.maxDBFS, dBFS) * 100f;
                } else {
                    if (GetFeatureState(talkAnim.feature) == talkState) {
                        CancelExpressionInstant(talkState);
                    }
                }
                talkState.skinnedMeshRenderer.SafeSetBlendShapeWeight(index, weight);
            }
        }

        private void BlinkUpdate() {
            blinkStopwatch += Time.deltaTime;

            // try blinking if surpassed the previously specified interval
            if (blinkStopwatch >= blinkInterval) {
                if (!inDeathState) {
                    foreach (BlendShapeAnimation animation in options.blinkAnimations) {
                        TryPlayAnimation(animation);
                    }

                    // if this was a double blink, toggle off and don't roll, else roll for one
                    if (doubleBlink) {
                        doubleBlink = false;
                    } else if (Random.value <= 0.1f) {
                        doubleBlink = true;
                    }

                } else {
                    doubleBlink = false;
                }

                // reset the stopwatch and create a new interval depending on if it's a double blink or not
                blinkStopwatch = 0f;

                if (doubleBlink) {
                    blinkInterval = 0.3f;
                } else {
                    blinkInterval = Random.Range(3f, 8f);
                }
            }
        }

        private void IdleUpdate() {
            foreach (IdleAnimation idleAnimation in options.conditionalIdleAnimations) {
                if (idleAnimation != null && idleAnimation.condition != null) {
                    bool check = idleAnimation.condition(this);
                    if (check) {
                        foreach (BlendShapeAnimation animation in idleAnimation.animations) {
                            TryPlayAnimation(animation);
                        }
                    } else if (idleAnimation.cancelOnConditionFalse) {
                        foreach (BlendShapeAnimation animation in idleAnimation.animations) {
                            ExpressionState currentExpressionState = GetFeatureState(animation.feature);
                            if (GetFeatureActive(animation.feature) && currentExpressionState?.animation == animation) {
                                CancelExpressionSmooth(currentExpressionState);
                            }
                        }
                    }
                }
            }
        }

        public override void MarkForDeletion() {
            CancelCurrentExpressionsInstant();
            base.MarkForDeletion();
        }
    }
}
