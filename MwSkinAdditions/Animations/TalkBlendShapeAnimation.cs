namespace MwSkinAdditions {
    public class TalkBlendShapeAnimation : BlendShapeAnimation {
        public float minDBFS;

        public float maxDBFS;

        public string meterRTPCName;

        public TalkBlendShapeAnimation(
            string meshName,
            string blendShapeName,
            int feature = -1,
            int priority = 0,
            bool blockBlinking = false,
            float minDBFS = -24f,
            float maxDBFS = -3f,
            string meterRTPCName = ""
           ) : base(meshName, blendShapeName, feature, priority, 0f, 0f, 0f, blockBlinking) {
            this.minDBFS = minDBFS;
            this.maxDBFS = maxDBFS;
            this.meterRTPCName = meterRTPCName;
        }
    }
}
