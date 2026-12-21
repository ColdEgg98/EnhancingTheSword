using UnityEngine;

namespace Expedition
{
    // World anchors follow the actors. Draw the trim at whole screen pixels.
    internal sealed class BrassHealthBar
    {
        private static readonly Color Ink = new Color32(34, 21, 29, 255);
        private static readonly Color Track = new Color32(61, 35, 39, 255);
        private static readonly Color Bronze = new Color32(164, 100, 49, 255);
        private static readonly Color Gold = new Color32(238, 190, 99, 255);
        private static readonly Color Light = new Color32(255, 233, 163, 255);
        private static readonly Color Ruby = new Color32(205, 41, 52, 255);
        private static readonly Color Jade = new Color32(36, 176, 124, 255);

        public Transform Anchor { get; }
        private readonly bool ally;
        private float value, trail, delay;
        private GUIStyle label;
        private int lastPercent = -1;
        private string percent;

        public BrassHealthBar(Transform anchor = null, bool ally = false)
        {
            Anchor = anchor;
            this.ally = ally;
        }

        public void Set(float ratio, bool reset = false)
        {
            ratio = Mathf.Clamp01(ratio);
            if (reset || ratio >= trail)
            {
                trail = ratio;
                delay = 0;
            }
            else if (ratio < value) delay = 0.14f;
            else if (delay > 0) delay -= Time.deltaTime;
            else trail = Mathf.MoveTowards(trail, ratio, Time.deltaTime * 1.6f);
            value = ratio;
        }

        private static void Box(float x, float y, float w, float h, Color color)
        {
            if (w <= 0 || h <= 0) return;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        private static void Jewel(float x, float y, int unit, Color stone)
        {
            for (int i = -4; i <= 4; i++)
            {
                int r = 4 - Mathf.Abs(i);
                float top = y + (i - 0.5f) * unit;
                Box(x-(r+0.5f)*unit, top, (2*r+1)*unit, unit, Ink);
                Box(x-(r-0.5f)*unit, top, (2*r-1)*unit, unit, i < 0 ? Light : Bronze);
                Box(x-(r-1.5f)*unit, top, (2*r-3)*unit, unit, stone);
            }
            Box(x-unit*1.5f, y-unit*1.5f, unit, unit, Color.white);
        }

        private void Gauge(float x, float y, float w, int h, int unit, bool boss)
        {
            var previous = GUI.color;
            Color stone = ally ? Jade : Ruby;
            float mid = y+h/2f;
            Box(x,y-3*unit,w,h+6*unit,Ink);
            Box(x,y-2*unit,w,unit,Gold);
            Box(x,y+h+unit,w,unit,Bronze);
            Box(x,y,w,h,Track);
            Box(x,y,Mathf.Round(w*trail),h,Gold);
            float filled = Mathf.Round(w*value);
            Box(x,y,filled,h,stone);
            Box(x,y,filled,unit,ally ? new Color(0.52f,1,0.74f) : new Color(1,0.49f,0.37f));
            Box(x,y+h-unit,filled,unit,ally ? new Color(0.06f,0.43f,0.31f) : new Color(0.56f,0.08f,0.16f));
            for (int side = -1; side <= 1; side += 2)
            {
                float end = side < 0 ? x : x+w;
                if (boss)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float length = (17-i*4)*unit;
                        float left = side < 0 ? end-length : end;
                        float top = mid+(i*4-7)*unit;
                        Box(left,top,length,4*unit,Ink);
                        Box(left+unit,top+unit,length-2*unit,unit,Light);
                        Box(left+unit,top+2*unit,length-2*unit,unit,Bronze);
                    }
                }
                Jewel(end,mid,boss ? unit*2 : unit,stone);
            }
            GUI.color = previous;
        }

        public void DrawOverhead(Camera camera)
        {
            if (!Anchor || !Anchor.gameObject.activeInHierarchy) return;
            Vector3 p = camera.WorldToScreenPoint(Anchor.position);
            if (p.z <= 0) return;
            float width = Mathf.Round(camera.pixelHeight * 0.30f / camera.orthographicSize);
            int unit = Mathf.Clamp(Mathf.RoundToInt(width/96),1,3);
            Gauge(Mathf.Round(p.x-width/2),Mathf.Round(Screen.height-p.y)-2*unit,width,4*unit,unit,false);
        }

        private void Text(string text, float centerY, int size, int outline)
        {
            label.fontSize = size;
            var rect = new Rect(0,centerY-size,Screen.width,size*2);
            GUI.color = Ink;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0)
                        GUI.Label(new Rect(rect.position + new Vector2(i,j)*outline,rect.size),text,label);
            GUI.color = new Color(1,0.96f,0.83f);
            GUI.Label(rect,text,label);
        }

        public void DrawBoss(string name, Font font)
        {
            label ??= new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(), wordWrap = false };
            label.normal.textColor = Color.white;
            var previous = GUI.color;
            float w = Mathf.Round(Mathf.Min(Screen.width*0.8f,1260));
            float x = Mathf.Round((Screen.width-w)/2);
            float y = Mathf.Round(Screen.height*0.84f);
            int h = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(w/48,Screen.height*0.028f)),12,22);
            int unit = h >= 17 ? 2 : 1;
            Gauge(x,y,w,h,unit,true);
            int size = Mathf.RoundToInt(h*1.65f);
            float titleY = y-size;
            Text(name,titleY,size,unit);
            float gap = Mathf.Ceil(label.CalcSize(new GUIContent(name)).x/2)+size*0.6f;
            float length = w/2-gap;
            if (length > 0)
                for (int side = -1; side <= 1; side += 2)
                {
                    float start = side < 0 ? x : x+w-length;
                    Box(start,titleY-unit,length,3*unit,Ink);
                    Box(start,titleY,length,unit,Gold);
                    Jewel(Screen.width/2f+side*gap,titleY,unit,Gold);
                }
            int hp = value <= 0 ? 0 : value >= 1 ? 100 : Mathf.Clamp(Mathf.RoundToInt(value*100),1,99);
            if (lastPercent != hp)
            {
                lastPercent = hp;
                percent = hp + "%";
            }
            Text(percent,y+h/2f,h+2,unit);
            GUI.color = previous;
        }
    }
}
