using UnityEngine;

namespace CrossTheLine.Minigames
{
    /// <summary>Pooled visual-only sprites. Gameplay timers remain owned by the existing game/aura.</summary>
    public sealed class FastingIllustratedAura : MonoBehaviour
    {
        internal const int ShieldBubbleOrderOffset = 9;
        internal const int ShieldOrderOffset = 12;
        internal const int PrayerBubbleOrderOffset = 15;
        internal const int PrayerLightOrderOffset = 16;
        internal static int PlayerOrder(SpriteRenderer body)
        {
            // SpriteRenderer stores sorting orders in a signed 16-bit range.
            int order = Mathf.Min(body.sortingOrder, short.MaxValue - PrayerLightOrderOffset);
            if (body.sortingOrder != order) body.sortingOrder = order;
            return order;
        }
        FastingPlayerAura aura;FastingTopDownGame game;SpriteRenderer artwork;
        UnityEngine.Rendering.Universal.PixelPerfectCamera pixelCamera;
        SpriteRenderer bubble,prayer,prayerAura;
        readonly SpriteRenderer[] water=new SpriteRenderer[6],sparks=new SpriteRenderer[3];
        float clock;
        public bool WaterVisible=>water[0]&&water[0].enabled;
        public bool PrayerVisible=>prayer&&prayer.enabled;
        SpriteRenderer Create(string name,Material material,int order)
        {
            var child=new GameObject(name);child.transform.SetParent(transform,false);var r=child.AddComponent<SpriteRenderer>();r.sharedMaterial=material;r.sortingLayerID=artwork.sortingLayerID;r.sortingOrder=artwork.sortingOrder+order;r.enabled=false;return r;
        }
        public void Initialize(FastingPlayerAura owner,FastingTopDownGame target,SpriteRenderer body,Material material)
        {
            aura=owner;game=target;artwork=body;PlayerOrder(artwork);
            pixelCamera=game.gameCamera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
            bubble=Create("IllustratedShieldMembrane",material,ShieldBubbleOrderOffset);prayer=Create("IllustratedPrayerLight",material,PrayerLightOrderOffset);
            prayerAura=Create("EditablePrayerAura",material,PrayerBubbleOrderOffset);
            for(int i=0;i<water.Length;i++)water[i]=Create("IllustratedWaterTrail"+i,material,-1);
            for(int i=0;i<sparks.Length;i++)sparks[i]=Create("IllustratedAcquireSpark"+i,material,11);
        }
        static Sprite Loop(Sprite[] frames,float clock,float fps,int count=-1)=>frames!=null&&frames.Length>0?frames[(int)(clock*fps)%Mathf.Max(1,count<0?frames.Length:count)]:null;
        void ShowPixelBubble(SpriteRenderer renderer, Sprite sprite, bool visible,
            Vector3 center, float alpha, float pixelScale = 1f)
        {
            renderer.enabled = visible && sprite;
            if (!renderer.enabled) return;
            renderer.sprite = sprite;
            renderer.color = new Color(1f, 1f, 1f, alpha);

            float screenPPU = pixelCamera && pixelCamera.enabled ? pixelCamera.assetsPPU : sprite.pixelsPerUnit;
            Vector3 parent = renderer.transform.parent.lossyScale;
            renderer.transform.localScale = new Vector3(
                pixelScale * sprite.pixelsPerUnit / (screenPPU * Mathf.Abs(parent.x)),
                pixelScale * sprite.pixelsPerUnit / (screenPPU * Mathf.Abs(parent.y)), 1f);
            renderer.transform.position = new Vector3(
                Mathf.Round(center.x * screenPPU) / screenPPU,
                Mathf.Round(center.y * screenPPU) / screenPPU, center.z);
        }
        static void Show(SpriteRenderer r,Sprite sprite,bool visible,Vector3 position,Vector2 size,float alpha=1)
        {
            r.enabled=visible&&sprite;if(!r.enabled)return;r.sprite=sprite;r.transform.position=position;r.color=new Color(1,1,1,alpha);
            var parent=r.transform.parent.lossyScale;r.transform.localScale=new Vector3(size.x/Mathf.Max(.001f,sprite.bounds.size.x*Mathf.Abs(parent.x)),size.y/Mathf.Max(.001f,sprite.bounds.size.y*Mathf.Abs(parent.y)),1);
        }
        public void Draw(float dt)
        {
            clock+=Mathf.Max(0,dt);var art=game.effectSprites;if(!art){Clear();return;}
            int order=PlayerOrder(artwork);
            bubble.sortingLayerID=prayer.sortingLayerID=prayerAura.sortingLayerID=artwork.sortingLayerID;
            bubble.sortingOrder=order+ShieldBubbleOrderOffset;
            prayer.sortingOrder=order+PrayerLightOrderOffset;
            prayerAura.sortingOrder=order+PrayerBubbleOrderOffset;
            Vector3 center=artwork.bounds.center;Vector2 radius=aura.MembraneRadii;float breaking=aura.BreakProgress;
            var bubbleFrame=aura.Breaking?FastingEffectSprites.Frame(art.bubble,art.bubble.Length-1):Loop(art.bubble,clock,4,Mathf.Max(1,art.bubble.Length-1));
            var bubbleSize=new Vector2(radius.x*2*64/53,radius.y*2*64/40)*(aura.Breaking?1+breaking*.7f:1);
            if(art.editableAuraSprites)ShowPixelBubble(bubble,bubbleFrame,game.Shielded||aura.Breaking,center,
                aura.Breaking?(1-breaking)*Mathf.Max(.5f,art.shieldBubbleOpacity):art.shieldBubbleOpacity);
            else Show(bubble,bubbleFrame,game.Shielded||aura.Breaking,center,bubbleSize,aura.Breaking?1-breaking:.9f);
            for(int i=0;i<sparks.Length;i++)
            {
                float angle=i*Mathf.PI*2f/sparks.Length+clock*.25f,t=aura.AcquireProgress;Vector3 offset=new Vector3(Mathf.Cos(angle)*(radius.x+t*.4f),Mathf.Sin(angle)*(radius.y+t*.4f));
                if(art.editableAuraSprites)ShowPixelBubble(sparks[i],art.spark,aura.Acquiring,center+offset,Mathf.Sin(t*Mathf.PI));
                else Show(sparks[i],art.spark,aura.Acquiring,center+offset,Vector2.one*.16f,Mathf.Sin(t*Mathf.PI));
            }
            Vector3 feet=new Vector3(center.x,artwork.bounds.min.y,center.z);
            for(int i=0;i<water.Length;i++)
            {
                float t=Mathf.Repeat(clock*1.7f+i/(float)water.Length,1);ShowPixelBubble(water[i],FastingEffectSprites.Frame(art.water,(int)(t*4)),aura.BoostVisible,feet+new Vector3((i%3-1)*.2f,-.08f-t*.9f,0),1-t,.5f);
            }
            bool praying=game.Running&&game.Praying;
            var at=new Vector3(center.x,artwork.bounds.max.y+.85f,center.z);
            if(art.editableAuraSprites)
            {
                var prayerReference=FastingEffectSprites.Frame(art.prayer,0);
                if(prayerReference)
                    at.y=artwork.bounds.max.y+(prayerReference.pivot.y+6f)/prayerReference.pixelsPerUnit;
                ShowPixelBubble(prayer,Loop(art.prayer,clock,5),praying,at,1f);
                ShowPixelBubble(prayerAura,Loop(art.prayerAura,clock,5),
                    praying,center,art.prayerAuraOpacity);
            }
            else {Show(prayer,Loop(art.prayer,clock,5),praying,at,Vector2.one*1.7f);prayerAura.enabled=false;}
        }
        public void Clear(){if(bubble)bubble.enabled=false;if(prayer)prayer.enabled=false;if(prayerAura)prayerAura.enabled=false;foreach(var r in water)if(r)r.enabled=false;foreach(var r in sparks)if(r)r.enabled=false;}
        void OnDisable(){Clear();}
    }
}
