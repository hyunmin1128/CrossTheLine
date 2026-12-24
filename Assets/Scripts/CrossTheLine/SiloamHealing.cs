using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class SiloamHealing : MonoBehaviour
{
    public Sprite courtyard, jesusIdle, jesusBending;
    public Sprite[] man;
    public TMP_FontAsset font;
    public float walkingSpeed = 44;
    enum Step { Start, Mix, Touch, Command, Walk, Wash, Sight }
    Step step;
    float time, x, stride;
    Image jesus, patient, shadow, hand, mud, drop, eyes, water;
    TMP_Text prompt;
    Transform stage;
    readonly Image[] sleeve=new Image[30], edge=new Image[30];
    void Arm(float x0,float y0,float x1,float y1,Color color)
    {
        for(int i=0;i<sleeve.Length;i++)
        {
            float t=i/(sleeve.Length-1f);
            float ax=Mathf.Lerp(x0,x1,t);
            float ay=Mathf.Lerp(y0,y1,t)+Mathf.Sin(t*Mathf.PI)*4;
            Place(edge[i],ax-3,ay-3);
            Place(sleeve[i],ax-2,ay-2);
            sleeve[i].color=color;
        }
    }

    Image Add(string id, float left, float top, float width, float height, string color, Sprite sprite=null)
    {
        var image = new GameObject(id,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(stage,false);
        var rect=image.rectTransform;
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
        rect.sizeDelta=new Vector2(width,height);
        Place(image,left,top);
        ColorUtility.TryParseHtmlString("#"+color,out var tint);
        image.color=tint;
        image.sprite=sprite;
        image.raycastTarget=false;
        return image;
    }
    void Place(Image image,float left,float top) =>
        image.rectTransform.anchoredPosition=new Vector2(Mathf.Round(left),-Mathf.Round(top));
    TMP_Text Label(string id,string value,float y,float size)
    {
        var label=new GameObject(id,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(stage,false);
        var rect=label.rectTransform;
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,1);
        rect.anchoredPosition=new Vector2(0,-y);
        rect.sizeDelta=new Vector2(900,75);
        rect.localScale=Vector3.one/3;
        label.font=font;
        label.fontSize=size;
        label.alignment=TextAlignmentOptions.Center;
        label.text=value;
        return label;
    }
    void Awake()
    {
        var canvas=new GameObject("Siloam Canvas",typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform,false);
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        stage=new GameObject("320x180",typeof(RectTransform)).transform;
        stage.SetParent(canvas.transform,false);
        ((RectTransform)stage).sizeDelta=new Vector2(320,180);
        Add("Background",0,0,320,180,"FFFFFF",courtyard);
        water=Add("Ripple",235,119,12,1,"C6FFEE");
        Add("Jesus shadow",65,119,31,3,"78523966");
        shadow=Add("Shadow",103,119,28,3,"78523966");
        jesus=Add("Jesus",66,62,29,58,"FFFFFF",jesusIdle);
        patient=Add("Man",103,63,28,57,"FFFFFF",man[0]);
        mud=Add("Clay",0,0,10,4,"794431");
        for(int i=0;i<edge.Length;i++) edge[i]=Add("Sleeve edge",0,0,7,7,"25191A");
        for(int i=0;i<sleeve.Length;i++) sleeve[i]=Add("Sleeve",0,0,5,5,"FFFFFF");
        hand=Add("Hand",0,0,6,4,"F6C18D");
        drop=Add("Drop",0,0,2,2,"B8F3FF");
        eyes=Add("Sight",0,0,3,3,"FFF2D9");
        foreach(int offset in new[]{0,5})
        {
            var white=Add("Eye",offset,0,3,3,"FFF2D9");
            var pupil=Add("Pupil",offset+1,0,2,3,"392320");
            white.transform.SetParent(eyes.transform,false);
            pupil.transform.SetParent(eyes.transform,false);
        }
        Add("Caption",12,144,296,26,"241D2DF2");
        Add("Gold",12,144,296,1,"F2CA81");
        Add("Reference",96,6,128,18,"392738E8");
        Label("Reference text","요한복음 9장 1-7절",2,24);
        prompt=Label("Instructions","",144,29);
        Restart();
    }
    void Restart()
    {
        x=103; stride=0;
        Enter(Step.Start);
        Draw();
    }
    void Enter(Step next)
    {
        step=next; time=0;
        prompt.text=step switch {
            Step.Start=>"날 때부터 맹인 된 사람   [E] 다가가기",
            Step.Mix=>"예수님께서 땅에 침을 뱉어 진흙을 개셨다.",
            Step.Touch=>"그의 눈에 진흙을 바르셨다.",
            Step.Command=>"“실로암 못에 가서 씻으라”   [E] 길을 나서기",
            Step.Walk=>"실로암 못으로 가세요   [D / →]",
            Step.Wash=>"그가 못에 가서 눈을 씻었다.",
            _=>"눈을 뜨자 앞이 보였다!   [R] 다시 보기"
        };
    }
    void Update()
    {
        var k=Keyboard.current;
        bool act=k!=null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame);
        int dir=k==null?0:(k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0);
        if(k!=null && k.rKey.wasPressedThisFrame) Restart();
        Tick(Time.deltaTime,act,dir);
    }
    void Tick(float dt,bool act,int dir)
    {
        time+=dt;
        switch(step)
        {
            case Step.Start: if(act) Enter(Step.Mix); break;
            case Step.Mix: if(time>=2) Enter(Step.Touch); break;
            case Step.Touch: if(time>=1.65f) Enter(Step.Command); break;
            case Step.Command: if(act) Enter(Step.Walk); break;
            case Step.Walk:
                var prev=x;
                x=Mathf.Clamp(x+dir*walkingSpeed*dt,103,202);
                stride+=Mathf.Abs(x-prev);
                prompt.text=x>=200?"[E] 물로 눈 씻기":"실로암 못으로 가세요   [D / →]";
                if(x>=200 && act) Enter(Step.Wash);
                break;
            case Step.Wash: if(time>=2.2f) Enter(Step.Sight); break;
        }
        Draw();
    }
    void Draw()
    {
        stage.localScale=Vector3.one*Mathf.Min(Screen.width/320f,Screen.height/180f);
        bool mix=step==Step.Mix, touch=step==Step.Touch, wash=step==Step.Wash;
        float bend=wash?Mathf.Sin(time*Mathf.PI/2.2f):0;
        float px=x+5*bend;
        var sprite=man[step==Step.Walk?(int)(stride/5)%man.Length:0];
        patient.sprite=sprite;
        patient.rectTransform.sizeDelta=new Vector2(sprite.rect.width,sprite.rect.height);
        float top=120-sprite.rect.height+8*bend;
        
        Place(shadow,x,119);
        var js=mix&&time>.35f?jesusBending:jesusIdle;
        jesus.sprite=js;
        jesus.rectTransform.sizeDelta=js.rect.size;
        Place(jesus,(mix?Mathf.Lerp(66,75,time*3):step==Step.Start?66:75),120-js.rect.height);
        bool clay=step>=Step.Touch && step<Step.Sight && (!wash||time<1.4f);
        mud.enabled=clay || (mix&&time>1);
        float reach=Mathf.SmoothStep(0,1,time/.8f);
        float mx=px+(step>=Step.Walk?13:5);
        float my=top+10;
        if(mix) Place(mud,92,117);
        else if(touch) Place(mud,Mathf.Lerp(92,mx,reach),Mathf.Lerp(117,my,reach));
        else Place(mud,mx,my);
        hand.enabled=touch||wash||mix&&time>1;
        if(mix) Place(hand,94+Mathf.Sin(time*16)*3,114);
        if(touch) Place(hand,Mathf.Lerp(92,mx,reach)-4,Mathf.Lerp(117,my,reach)+2);
        float scoop=Mathf.PingPong(time*1.5f,1);
        if(wash) Place(hand,Mathf.Lerp(231,px+17,scoop),Mathf.Lerp(116,my+3,scoop));

        bool left=step<Step.Walk;
        patient.rectTransform.localScale=new Vector3(left?-1:1,1,1);
        Place(patient,px+(left?sprite.rect.width:0),top);
        bool showArm=touch||wash||mix&&time>1;
        foreach(var part in sleeve) part.enabled=showArm;
        foreach(var part in edge) part.enabled=showArm;
        if(showArm)
        {
            var target=hand.rectTransform.anchoredPosition;
            Arm(wash?px+5:mix?87:85,wash?top+24:mix?95:87,target.x+1,-target.y+2,
                wash?new Color32(156,135,81,255):new Color32(213,202,192,255));
        }
        drop.enabled=mix&&time>.55f&&time<1.05f || wash;
        if(mix) Place(drop,98,Mathf.Lerp(83,117,(time-.55f)*2));
        if(wash) Place(drop,px+21,my+5+Mathf.Repeat(time*55,30));
        eyes.enabled=step==Step.Sight;
        eyes.gameObject.SetActive(eyes.enabled);
        Place(eyes,px+14,top+11);
        Place(water,237+Mathf.Sin(Time.time*2)*5,119);
    }
}