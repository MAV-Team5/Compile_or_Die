using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 랜섬웨어 보스 1페이즈 체력을 다 깎았을 때 나오는 연출. 끝나면 보스가 2페이즈로 넘어간다.
///
/// <list type="number">
/// <item><b>복호화 키 타이핑</b> — 화면에 뜬 키(예: <c>7FKM-XZ9P</c>)를 제한 시간 안에 친다.
///       맞힌 글자는 초록, 틀리면 빨갛게 번쩍이며 흔들린다. 성공/실패 결과를 돌려준다.</item>
/// <item><b>가짜 클리어 화면</b> — 터미널풍 <c>STAGE CLEAR</c>. 종료 로그가 한 줄씩 찍히고 로비로 돌아가는 진행바가 찬다.</item>
/// <item><b>배신</b> — 진행바가 99% 에서 멈추고 글자가 깨지며 화면이 붉게 흔들린다 → "아직 끝나지 않았다".</item>
/// </list>
///
/// 그동안 게임은 통째로 멈춘다(<see cref="TimeControl.Hold"/>), 플레이어·보스 둘 다 무적.
/// 성공하든 실패하든 <b>반드시</b> 끝까지 가서 콜백을 부른다 — 기믹 때문에 진행이 막히지 않게.
/// 중간에 지워져도 OnDestroy 에서 멈춤·무적·입력 구독을 푼다.
/// 연출은 unscaled 시간으로 돈다.
/// </summary>
public class RansomwareFinale : MonoBehaviour
{
    // 게임 단축키(R 리롤, B 배경, 1~5 증강 선택, Space 대시)와 이동(WASD)·혼동 글자(I O 0 1 G)를 뺀 글자
    const string KeyChars = "CFHJKLMNPTUVXYZ6789";
    const int KeyGroups = 2;
    const int GroupLength = 4;
    const float TypeTime = 9f;

    static readonly Color Blood = new(1f, 0.16f, 0.22f);
    static readonly Color Term = new(0.36f, 1f, 0.54f);
    static readonly Color Amber = new(1f, 0.85f, 0.3f);

    GameObject overlay;
    Image backdrop, flash;
    RectTransform panel;
    TextMeshProUGUI title, sub, keyText, timerText, body, footer;
    Image barBack, barFill;

    string key;          // 하이픈 포함, 화면에 보이는 그대로
    int typed;           // 맞힌 글자 수(하이픈 제외)
    float wrongFlash;
    bool typing;

    PlayerHealth playerHealth;
    Enemy boss;
    bool holding;
    bool finished;
    Action<bool> onDone;

    /// <summary>연출을 시작한다. <paramref name="done"/> 은 타이핑 성공 여부를 받는다(연출이 다 끝난 뒤 한 번).</summary>
    public void Play(Enemy target, Action<bool> done)
    {
        onDone = done;

        TimeControl.Hold(this);
        holding = true;

        boss = target;
        if (boss != null) boss.Invulnerable = true;

        if (GameManager.instance != null && GameManager.instance.player != null)
            playerHealth = GameManager.instance.player.GetComponent<PlayerHealth>();
        if (playerHealth != null) playerHealth.PushInvulnerable();

        key = MakeKey();
        Build();
        StartCoroutine(Run());
    }

    // ── 흐름 ────────────────────────────────────────────────

    IEnumerator Run()
    {
        // 1) 복호화 키 타이핑
        bool success = false;
        yield return Typing(ok => success = ok);

        // 결과 한 번 크게
        title.text = success ? "ACCESS GRANTED" : "ACCESS DENIED";
        title.color = success ? Term : Blood;
        sub.text = success ? "복호화 성공 — 잠긴 증강이 모두 풀린다" : "시간 초과 — 증강 하나가 잠긴다";
        Flash(success ? Term : Blood, 0.6f);
        yield return Wait(0.9f);

        // 2) 컴파일 성공 로그가 쏟아진다
        yield return CompileScroll();

        // 3) 진짜 클리어 화면(결과 씬을 겹쳐 띄운다)
        yield return RealClear();

        // 4) 글리치 — 결과 화면이 깨지고 흔들리며 2페이즈로
        yield return Glitch();

        Finish(success);
    }

    IEnumerator Typing(Action<bool> result)
    {
        title.text = "!! DECRYPTION KEY REQUIRED !!";
        title.color = Blood;
        sub.text = "복호화 키를 그대로 입력하라 — 제한 시간 안에 못 치면 증강 하나가 잠긴다";
        body.text = "";
        footer.text = "키보드로 입력 · 하이픈(-)은 건너뛴다";
        keyText.gameObject.SetActive(true);
        timerText.gameObject.SetActive(true);
        SetBar(1f, Amber);

        typing = true;
        if (Keyboard.current != null) Keyboard.current.onTextInput += OnText;

        float remain = TypeTime;
        int total = KeyGroups * GroupLength;
        while (remain > 0f && typed < total)
        {
            remain -= Time.unscaledDeltaTime;
            wrongFlash = Mathf.Max(0f, wrongFlash - Time.unscaledDeltaTime);

            keyText.text = RenderKey();
            timerText.text = $"{Mathf.Max(0f, remain):0.0}s";
            timerText.color = remain < 3f && Mathf.Sin(Time.unscaledTime * 20f) > 0f ? Blood : Color.white;
            SetBar(remain / TypeTime, remain < 3f ? Blood : Amber);

            // 틀리면 키 줄이 옆으로 떨린다
            keyText.rectTransform.anchoredPosition = new Vector2(wrongFlash > 0f ? UnityEngine.Random.Range(-14f, 14f) : 0f, 10f);
            yield return null;
        }

        typing = false;
        if (Keyboard.current != null) Keyboard.current.onTextInput -= OnText;

        keyText.text = RenderKey();
        keyText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
        result(typed >= total);
    }

    void OnText(char c)
    {
        if (!typing || char.IsWhiteSpace(c) || c == '-') return;

        char want = NextChar();
        if (want == '\0') return;

        if (char.ToUpperInvariant(c) == want) typed++;
        else
        {
            wrongFlash = 0.25f;
            Flash(Blood, 0.12f);
        }
    }

    // ── 2) 컴파일 성공 로그가 쏟아진다 ─────────────────────

    IEnumerator CompileScroll()
    {
        keyText.gameObject.SetActive(false);
        timerText.gameObject.SetActive(false);
        backdrop.color = new Color(0.01f, 0.04f, 0.02f, 0.97f);

        title.text = "$ gcc -o stage_01 main.c";
        title.color = Term;
        sub.text = "";
        footer.text = "";
        body.color = Term;
        body.rectTransform.sizeDelta = new Vector2(1500f, 560f);
        body.rectTransform.anchoredPosition = new Vector2(0f, -40f);
        body.fontSize = 26f;

        string[] files =
        {
            "main.c", "player.c", "augment_core.c", "spawner.c", "enemy_ai.c", "ransomware.c", "crypto/aes256.c",
            "crypto/key_exchange.c", "net/firewall.c", "io/filesystem.c", "ui/hud.c", "render/sprite.c",
            "audio/bgm.c", "save/progress.c", "stage/stage_01.c", "boss/ransomware_v1.c",
        };

        var log = new List<string>();
        const int visible = 16;
        int step = 0;
        float progress = 0f;

        // 처음엔 띄엄띄엄, 갈수록 빠르게 — 줄이 위로 쏟아져 올라간다
        while (progress < 1f)
        {
            string f = files[step % files.Length];
            string line = (step % 5) switch
            {
                0 => $"  CC      {f}",
                1 => $"  CC      {f}  [ok]",
                2 => $"  LD      obj/{f.Replace(".c", ".o")}",
                3 => $"  scan    {f} ... 0 threats",
                _ => $"  decrypt {f} ... restored",
            };
            log.Add(line);
            if (log.Count > visible) log.RemoveAt(0);
            step++;

            progress = Mathf.Min(1f, step / 70f);
            body.text = string.Join("\n", log);
            SetBar(progress, Term);
            footer.text = $"building ... {Mathf.RoundToInt(progress * 100f)}%";

            yield return Wait(Mathf.Lerp(0.08f, 0.012f, progress));
        }

        log.Add("");
        log.Add("  <b>Build succeeded.</b>  0 error(s), 0 warning(s)");
        log.Add("  RANSOMWARE.exe ........ <b>terminated</b>");
        while (log.Count > visible) log.RemoveAt(0);
        body.text = string.Join("\n", log);
        footer.text = "COMPILE SUCCEEDED";
        Flash(Term, 0.3f);
        yield return Wait(0.9f);
    }

    // ── 3) 진짜 클리어 화면 → 4) 글리치 ────────────────────

    const string ResultSceneName = "StageResult";

    Scene resultScene;
    bool resultLoaded;
    bool swappedResult;
    RunResult previousResult;

    /// <summary>
    /// 런이 진짜 끝났을 때 뜨는 결과 씬을 그대로 겹쳐 띄운다 — 지금까지의 기록(시간·처치·레벨·보상)으로 채운다.
    /// 보상 지급·저장은 하지 않는다. 버튼·음악·메뉴·카메라가 실제로 움직이지 않게 Start 전에 꺼 둔다.
    /// </summary>
    IEnumerator RealClear()
    {
        previousResult = RunResult.Last;
        swappedResult = true;
        RunResult fake = RunDirector.Current != null ? RunDirector.Current.PreviewResult(true) : new RunResult { Cleared = true };
        if (fake.BossesDefeated != null && !fake.BossesDefeated.Contains("Ransomware")) fake.BossesDefeated.Add("Ransomware");
        RunResult.Last = fake;

        SceneManager.sceneLoaded += OnResultLoaded;
        AsyncOperation op = null;
        try { op = SceneManager.LoadSceneAsync(ResultSceneName, LoadSceneMode.Additive); }
        catch (Exception e) { Debug.LogWarning($"[RansomwareFinale] 결과 씬을 못 불렀다: {e.Message}"); }

        if (op == null)
        {
            // 결과 씬을 못 부르면 직접 그린 화면으로 대신한다
            SceneManager.sceneLoaded -= OnResultLoaded;
            yield return DrawnClear();
            yield break;
        }

        while (!op.isDone) yield return null;
        SceneManager.sceneLoaded -= OnResultLoaded;

        // 결과 패널이 Start 에서 시간 멈춤을 전부 푼다 — 두 프레임 기다렸다 다시 붙잡는다
        yield return null;
        yield return null;
        TimeControl.Hold(this);
        holding = true;

        // 우리 화면은 잠시 끈다 — 진짜 클리어 화면만 보이게
        SetOverlayVisible(false);
        yield return Wait(2.6f);
    }

    void OnResultLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != ResultSceneName) return;

        resultScene = scene;
        resultLoaded = true;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            // 음악·메뉴(단축키·업그레이드 열기)는 Start 에서 움직인다 — 그 전에 끈다
            foreach (BgmSource b in root.GetComponentsInChildren<BgmSource>(true)) b.enabled = false;
            foreach (MenuManager m in root.GetComponentsInChildren<MenuManager>(true)) m.enabled = false;
            // 버튼 단축키(R 다시하기 등)가 진짜 버튼을 누르지 않게
            foreach (ButtonHotkey h in root.GetComponentsInChildren<ButtonHotkey>(true)) h.enabled = false;
            foreach (EventSystem es in root.GetComponentsInChildren<EventSystem>(true)) es.gameObject.SetActive(false);
            foreach (AudioListener al in root.GetComponentsInChildren<AudioListener>(true)) al.enabled = false;

            // 카메라는 배경색만 칠한다(게임 세상을 다시 그리지 않게), 게임 카메라보다 위에
            foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
            {
                cam.cullingMask = 0;
                cam.depth = 100f;
            }

            // 결과 화면을 HUD 위로, 버튼은 눌리지 않게
            foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
            {
                if (!c.isRootCanvas) continue;
                c.sortingOrder += 490;
                CanvasGroup g = c.GetComponent<CanvasGroup>();
                if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
                g.interactable = false;
                g.blocksRaycasts = false;
            }
        }
    }

    IEnumerator Glitch()
    {
        HalloweenIntro.PlayNoise();

        // 결과 화면의 글자와 판을 모은다
        var texts = new List<TMP_Text>();
        var originals = new List<string>();
        var rects = new List<RectTransform>();
        var homes = new List<Vector2>();
        if (resultLoaded && resultScene.IsValid())
        {
            foreach (GameObject root in resultScene.GetRootGameObjects())
            {
                foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true)) { texts.Add(t); originals.Add(t.text); }
                foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (!c.isRootCanvas) continue;
                    foreach (Transform child in c.transform)
                        if (child is RectTransform rt) { rects.Add(rt); homes.Add(rt.anchoredPosition); }
                }
            }
        }

        // 우리 화면을 다시 켜되 바탕은 비워 둔다 — 깨지는 건 진짜 결과 화면이다
        SetOverlayVisible(true);
        backdrop.color = Color.clear;
        title.text = sub.text = body.text = footer.text = "";
        barBack.gameObject.SetActive(false);

        const float time = 1.8f;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = t / time;

            // 화면이 점점 거세게 흔들린다
            float shake = Mathf.Lerp(4f, 42f, k);
            for (int i = 0; i < rects.Count; i++)
                if (rects[i] != null) rects[i].anchoredPosition = homes[i] + UnityEngine.Random.insideUnitCircle * shake;

            // 글자가 깨지고 피처럼 붉게 물든다
            Color c = Color.Lerp(Color.white, Blood, Mathf.Clamp01(k * 1.5f));
            for (int i = 0; i < texts.Count; i++)
            {
                if (texts[i] == null) continue;
                texts[i].text = Scramble(StripTags(originals[i]), Mathf.Clamp01(k * 1.3f));
                texts[i].color = c;
            }

            // 붉은 막이 점점 덮는다 + 번쩍임
            backdrop.color = new Color(0.15f, 0f, 0.02f, Mathf.Lerp(0f, 0.85f, k * k));
            if (UnityEngine.Random.value < 0.15f) Flash(Blood, 0.06f);
            yield return null;
        }

        // 결과 화면을 걷고 진짜 메시지
        UnloadResult();
        backdrop.color = new Color(0.12f, 0f, 0.02f, 0.96f);
        title.color = sub.color = body.color = Blood;
        title.text = "JUST KIDDING.";
        sub.text = "YOUR FILES ARE STILL ENCRYPTED — 아직 끝나지 않았다";
        body.alignment = TextAlignmentOptions.Center;
        body.rectTransform.anchoredPosition = new Vector2(0f, 20f);
        body.text = "> RANSOMWARE.exe ........ <b>RESTARTING (v2.0)</b>";
        Flash(Blood, 0.4f);

        // 마지막 큰 흔들림 — 2페이즈 시작 신호
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            panel.anchoredPosition = UnityEngine.Random.insideUnitCircle * Mathf.Lerp(44f, 0f, t / 0.6f);
            yield return null;
        }
        panel.anchoredPosition = Vector2.zero;
        yield return Wait(0.6f);
    }

    void UnloadResult()
    {
        if (resultLoaded && resultScene.IsValid() && resultScene.isLoaded)
            SceneManager.UnloadSceneAsync(resultScene);
        resultLoaded = false;

        if (swappedResult)
        {
            RunResult.Last = previousResult;
            swappedResult = false;
        }
    }

    void SetOverlayVisible(bool on)
    {
        if (overlay != null) overlay.GetComponent<Canvas>().enabled = on;
    }

    static string StripTags(string s) => Regex.Replace(s ?? "", "<.*?>", "");

    /// <summary>결과 씬을 못 부를 때만 쓰는 대체 화면.</summary>
    IEnumerator DrawnClear()
    {
        backdrop.color = new Color(0.01f, 0.04f, 0.02f, 0.96f);
        title.text = "COMPILE SUCCEEDED";
        title.color = Term;
        sub.text = "STAGE 01 CLEAR";
        body.text = "";
        SetBar(0.99f, Term);
        footer.text = "returning to lobby ... 99%";
        yield return Wait(2f);
    }

    // ── 키 ──────────────────────────────────────────────────

    static string MakeKey()
    {
        var sb = new StringBuilder();
        for (int g = 0; g < KeyGroups; g++)
        {
            if (g > 0) sb.Append('-');
            for (int i = 0; i < GroupLength; i++)
                sb.Append(KeyChars[UnityEngine.Random.Range(0, KeyChars.Length)]);
        }
        return sb.ToString();
    }

    char NextChar()
    {
        int n = 0;
        foreach (char c in key)
        {
            if (c == '-') continue;
            if (n == typed) return c;
            n++;
        }
        return '\0';
    }

    /// <summary>맞힌 글자는 초록, 지금 칠 글자는 노랑 밑줄(틀리면 빨강), 남은 글자는 흐리게.</summary>
    string RenderKey()
    {
        var sb = new StringBuilder();
        int n = 0;
        foreach (char c in key)
        {
            if (c == '-') { sb.Append("<color=#FFFFFF66>-</color>"); continue; }

            if (n < typed) sb.Append("<color=#5CFF8A>").Append(c).Append("</color>");
            else if (n == typed)
            {
                string col = wrongFlash > 0f ? "#FF2A3A" : "#FFD94D";
                sb.Append("<color=").Append(col).Append("><u>").Append(c).Append("</u></color>");
            }
            else sb.Append("<color=#FFFFFF8C>").Append(c).Append("</color>");
            n++;
        }
        return sb.ToString();
    }

    static string Scramble(string s, float amount)
    {
        const string junk = "#$%&@!?*/<>=+01";
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == '\n' || c == ' ' || UnityEngine.Random.value > amount) sb.Append(c);
            else sb.Append(junk[UnityEngine.Random.Range(0, junk.Length)]);
        }
        return sb.ToString();
    }

    // ── 화면 ────────────────────────────────────────────────

    void Build()
    {
        overlay = new GameObject("Ransomware Finale Overlay");
        var canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 495;   // 보스 배너(480)·컷인 위
        var scaler = overlay.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        backdrop = FullImage(overlay.transform, "Backdrop", new Color(0.08f, 0f, 0.01f, 0.92f));

        var p = new GameObject("Panel", typeof(RectTransform));
        p.transform.SetParent(overlay.transform, false);
        panel = (RectTransform)p.transform;
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;

        title = Text(panel, "Title", 84f, Blood, new Vector2(0f, 300f));
        sub = Text(panel, "Sub", 34f, Color.white, new Vector2(0f, 210f));
        keyText = Text(panel, "Key", 120f, Color.white, new Vector2(0f, 10f));
        keyText.characterSpacing = 18f;
        timerText = Text(panel, "Timer", 44f, Color.white, new Vector2(0f, -120f));
        body = Text(panel, "Body", 34f, Term, new Vector2(0f, 20f));
        body.alignment = TextAlignmentOptions.Left;
        body.rectTransform.sizeDelta = new Vector2(1100f, 320f);
        footer = Text(panel, "Footer", 30f, Color.white, new Vector2(0f, -330f));

        // 진행바(타이핑 남은 시간 / 가짜 로비 이동)
        barBack = Box(panel, "Bar Back", new Vector2(1000f, 26f), new Vector2(0f, -270f), new Color(1f, 1f, 1f, 0.12f));
        barFill = Box(barBack.rectTransform, "Bar Fill", new Vector2(1000f, 26f), Vector2.zero, Amber);
        barFill.rectTransform.anchorMin = barFill.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
        barFill.rectTransform.anchoredPosition = Vector2.zero;

        flash = FullImage(overlay.transform, "Flash", Color.clear);
    }

    void SetBar(float k, Color c)
    {
        barFill.rectTransform.sizeDelta = new Vector2(1000f * Mathf.Clamp01(k), 26f);
        barFill.color = c;
    }

    Coroutine flashRoutine;

    void Flash(Color c, float time)
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(c, time));
    }

    IEnumerator FlashRoutine(Color c, float time)
    {
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            if (flash == null) yield break;
            flash.color = new Color(c.r, c.g, c.b, 0.45f * (1f - t / time));
            yield return null;
        }
        if (flash != null) flash.color = Color.clear;
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    static Image FullImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Image Box(RectTransform parent, string name, Vector2 size, Vector2 pos, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI Text(RectTransform parent, string name, float size, Color color, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1700f, size * 1.5f);
        rt.anchoredPosition = pos;

        var t = go.AddComponent<TextMeshProUGUI>();
        if (UiTheme.Current != null && UiTheme.Current.mono != null) t.font = UiTheme.Current.mono;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }

    // ── 정리 ────────────────────────────────────────────────

    void Finish(bool success)
    {
        if (finished) return;
        finished = true;

        Unfreeze();
        Action<bool> cb = onDone;
        onDone = null;
        cb?.Invoke(success);
        Destroy(gameObject);
    }

    void Unfreeze()
    {
        if (typing && Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
        typing = false;

        if (holding)
        {
            TimeControl.Release(this);
            holding = false;
        }
        if (playerHealth != null)
        {
            playerHealth.PopInvulnerable();
            playerHealth = null;
        }
        if (boss != null)
        {
            boss.Invulnerable = false;
            boss = null;
        }
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnResultLoaded;
        UnloadResult();
        Unfreeze();
        if (overlay != null) Destroy(overlay);

        // 중간에 지워졌어도 보스는 2페이즈로 넘어가야 한다 — 실패로 알린다
        if (!finished)
        {
            finished = true;
            onDone?.Invoke(false);
        }
    }
}
