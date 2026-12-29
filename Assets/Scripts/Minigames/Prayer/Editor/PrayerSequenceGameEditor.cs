using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using CrossTheLine.Minigames;

[CustomEditor(typeof(PrayerSequenceGame))]
public sealed class PrayerSequenceGameEditor : Editor
{
    bool verses, rounds, words, artwork, timing, wiring;

    void Field(string property, string label)
    {
        EditorGUILayout.PropertyField(serializedObject.FindProperty(property), new GUIContent(label), true);
    }

    // Edit the original uGUI component so the Scene view and saved text agree.
    void Control(Component control, string property, string label)
    {
        if (!control) return;
        using (var ui = new SerializedObject(control))
        {
            EditorGUILayout.PropertyField(ui.FindProperty(property), new GUIContent(label));
            ui.ApplyModifiedProperties();
        }
    }

    void Caption(Component item, string name)
    {
        if (item) Control(item, "m_Text", name);
    }

    static bool Section(ref bool open, string title)
    {
        open = EditorGUILayout.BeginFoldoutHeaderGroup(open, title);
        EditorGUILayout.EndFoldoutHeaderGroup();
        return open;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var game = (PrayerSequenceGame)target;
        if (Application.isPlaying)
            EditorGUILayout.HelpBox("저장할 내용은 Play 모드를 종료한 뒤 수정하세요.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (Section(ref verses, "기도문 · Verses"))
            {
                EditorGUILayout.HelpBox("구절 번호는 0부터 시작합니다. Words는 퍼즐과 엔딩에 함께 쓰입니다. Voice에 해당 구절의 녹음을 넣으면 그 길이에 맞춰 표시합니다.", MessageType.Info);
                Field("verses", "Verses");
                Field("fullPrayer", "엔딩 전체 낭독 · Full Prayer");
            }
            if (Section(ref words, "화면 문구 · Text"))
            {
                Caption(game.titleText, "시작 제목");
                Caption(game.helpText, "조작 설명");
                Caption(game.begin, "시작 버튼");
                Field("prompts", "Prompts");
                Caption(game.review, "구절 다시 보기");
                Caption(game.endingTitle, "엔딩 제목");
                Caption(game.replay, "전체 다시 보기");
                Caption(game.restart, "다시 시작");
                Caption(game.next, "다음 씬 버튼");
            }
            if (Section(ref rounds, "구간별 배경과 순서 · Rounds"))
            {
                EditorGUILayout.HelpBox("Sky는 구간 배경, First는 시작 구절 번호, Count는 이어 붙일 구절 수입니다. Extra에는 다른 구절 번호를 넣으세요. -1은 추가 구절 없음입니다. 3개를 맞출 때는 Extra를 쓰지 않습니다.", MessageType.Info);
                Field("rounds", "Rounds");
            }
            if (Section(ref artwork, "배경과 구름 · Artwork"))
            {
                Control(game.sky, "m_Sprite", "시작 배경");
                Field("endingSky", "엔딩 배경");
                Field("cloudSprite", "공통 구름");
                Field("reachedColor", "현재까지의 마름모");
                Field("upcomingColor", "남은 마름모");
                Field("verseColor", "기본 글자색");
                Field("selectedColor", "정답 글자색");
                Field("glowColor", "구름 강조색");
                Field("topCloud", "두 구름 배치 · 위");
                Field("bottomCloud", "두 구름 배치 · 아래");
                EditorGUILayout.HelpBox("구름이 3개일 때는 Verse clouds 아래 Cloud 1~3의 Rect Transform 위치를 사용합니다.", MessageType.None);
            }
            if (Section(ref timing, "진행 시간과 이동 · Timing"))
            {
                Field("readingSeconds", "무음 구절 표시 시간 (초)");
                Field("hintDelay", "힌트 대기 (초)");
                Field("solvedSeconds", "정답 후 대기 (초)");
                Field("skyBlendSeconds", "라운드 배경 전환 (초)");
                Field("fadeSeconds", "엔딩 배경 전환 (초)");
                Field("descentSeconds", "두루마리 하강 시간 (초)");
                Field("nextSceneName", "다음 씬 이름");
            }
            if (Section(ref wiring, "씬 연결 · References"))
                DrawPropertiesExcluding(serializedObject, "m_Script", "verses", "rounds", "prompts",
                    "cloudSprite", "reachedColor", "upcomingColor", "verseColor", "selectedColor", "glowColor", "topCloud", "bottomCloud",
                    "fullPrayer", "solvedSeconds", "skyBlendSeconds", "fadeSeconds", "descentSeconds",
                    "readingSeconds", "hintDelay", "endingSky", "nextSceneName");
        }
        serializedObject.ApplyModifiedProperties();
        string issue = game.ConfigurationIssue();
        if (issue != null) EditorGUILayout.HelpBox(issue, MessageType.Error);
    }
}
