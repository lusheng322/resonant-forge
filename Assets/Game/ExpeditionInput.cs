using UnityEngine;

public sealed partial class Expedition
{
    readonly KeyCode[] keys={KeyCode.Q,KeyCode.E};
    Page settingsFrom;
    int listening;
    string bindingError;
    static readonly KeyCode[] Candidates=(KeyCode[])System.Enum.GetValues(typeof(KeyCode));

    static bool Allowed(KeyCode key)
    {
        if(key==KeyCode.W || key==KeyCode.A || key==KeyCode.S || key==KeyCode.D) return false;
        int k=(int)key;
        return k>=97 && k<=122 || k>=48 && k<=57 ||
            k>=(int)KeyCode.Mouse1 && k<=(int)KeyCode.Mouse6 ||
            k>=(int)KeyCode.Keypad0 && k<=(int)KeyCode.Keypad9 ||
            key==KeyCode.Space || key==KeyCode.Tab || key==KeyCode.LeftControl ||
            key==KeyCode.RightControl || key==KeyCode.LeftAlt || key==KeyCode.RightAlt ||
            key==KeyCode.Comma || key==KeyCode.Period || key==KeyCode.Slash;
    }
    void LoadBindings()
    {
        keys[0]=(KeyCode)PlayerPrefs.GetInt(Key+"key0",(int)KeyCode.Q);
        keys[1]=(KeyCode)PlayerPrefs.GetInt(Key+"key1",(int)KeyCode.E);
        if(!Allowed(keys[0]) || !Allowed(keys[1]) || keys[0]==keys[1])
        { keys[0]=KeyCode.Q; keys[1]=KeyCode.E; }
        RefreshLabels();
    }

    readonly string[] labels=new string[2];
    void RefreshLabels()
    {
        for(int i=0;i<2;i++)
        {
            var key=keys[i];
            labels[i]=key switch {
                KeyCode.Mouse1=>"右键", KeyCode.Mouse2=>"中键", KeyCode.Space=>"空格",
                KeyCode.LeftControl=>"左Ctrl", KeyCode.RightControl=>"右Ctrl",
                KeyCode.LeftAlt=>"左Alt", KeyCode.RightAlt=>"右Alt",
                KeyCode.Comma=>",",KeyCode.Period=>".",KeyCode.Slash=>"/",
                _=>key.ToString().Replace("Alpha","").Replace("Keypad","小").Replace("Mouse","鼠")
            };
        }
    }
    public string Binding(int index) => labels[index];
    public int Skill(int index) => data==null?-1:data.Slot(index);
    public int Pressed()
    {
        for(int i=0;i<2;i++) if(Input.GetKeyDown(keys[i])) return Skill(i);
        return -1;
    }
    void Settings(Page from) { settingsFrom=from; Show(Page.Settings); }
    void Listen(int index) { listening=index; bindingError=""; Show(Page.Bind); }
    void SaveKeys()
    {
        for(int i=0;i<2;i++) PlayerPrefs.SetInt(Key+"key"+i,(int)keys[i]);
        PlayerPrefs.Save();
        RefreshLabels();
    }
    bool Bind(int slot,KeyCode key)
    {
        if(!Allowed(key)) return false;
        if(keys[1-slot]==key) keys[1-slot]=keys[slot];
        keys[slot]=key;
        SaveKeys();
        return true;
    }
    void PollBinding()
    {
        if(Input.GetKeyDown(KeyCode.Escape)) { Show(Page.Settings); return; }
        if(!Input.anyKeyDown) return;
        foreach(var k in Candidates)
        {
            if(!Allowed(k) || !Input.GetKeyDown(k)) continue;
            Bind(listening,k);
            Show(Page.Settings);
            return;
        }
        bindingError="该键不可用，请换一个按键";
        Show(Page.Bind);
    }
}
