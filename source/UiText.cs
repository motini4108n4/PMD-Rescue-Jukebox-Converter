namespace RedBlue;

static class UiText
{
    static readonly Dictionary<string,string[]> Extra=new()
    {
        ["wikiReference"]="場面・出典を参照|Scene and sources|장면 및 출처|场景与来源|場景與來源".Split('|'),
        ["wikiNoNotes"]="この曲の補足資料はありません。|No reference notes are available for this track.|이 곡의 참고 자료가 없습니다.|此曲目暂无参考资料。|此曲目暫無參考資料。".Split('|'),
        ["wikiNames"]="Wiki 掲載名の文字列照合候補（ID 未確定）|Wiki title text candidates (ID unverified)|Wiki 표기 후보 (ID 미확인)|Wiki 标题文字候选（ID 待确认）|Wiki 標題文字候選（ID 待確認）".Split('|'),
        ["wikiScope"]="公式表記の候補（ID 対応は別途確認）|Official spelling candidate (ID unverified)|공식 표기 후보 (ID 미확인)|官方表记候选（ID 待确认）|官方表記候選（ID 待確認）".Split('|'),
        ["wikiCandidates"]="既存候補（日本語 / English）|Existing candidates (Japanese / English)|기존 후보 (일본어 / 영어)|现有候选（日语 / 英语）|現有候選（日語 / 英語）".Split('|'),
        ["wikiScene"]="Wiki の場面・名称メモ（曲名側の情報、ID対応未確定）|Wiki title notes (Japanese, ID unverified)|Wiki 곡명 메모 (ID 미확인)|Wiki 曲名备注（ID 待确认）|Wiki 曲名備註（ID 待確認）".Split('|'),
        ["wikiRelated"]="DX 側の場面候補（原作は未確認）|DX scene candidates (original unverified)|DX 장면 후보 (원작 미확인)|DX 场景候选（原作待确认）|DX 場景候選（原作待確認）".Split('|'),
        ["wikiScripts"]="既存 PlayBgm 参照|Existing PlayBgm references|기존 PlayBgm 참조|现有 PlayBgm 引用|現有 PlayBgm 參照".Split('|'),
        ["wikiAudio"]="既存の音響比較候補（同一曲は未確定）|Existing audio candidates (unconfirmed)|기존 음향 후보 (미확정)|现有音频候选（未确认）|現有音訊候選（未確認）".Split('|'),
        ["wikiStatus"]="既存の照合状態|Existing match status|기존 대조 상태|现有匹配状态|現有比對狀態".Split('|'),
        ["wikiOfficial"]="公式出典|Official source|공식 출처|官方来源|官方來源".Split('|'),
        ["wikiSource"]="Wiki 出典|Wiki source|Wiki 출처|Wiki 来源|Wiki 來源".Split('|'),
        ["selectGame"]="作品を選択|Select game|작품 선택|选择作品|選擇作品".Split('|'),
        ["redgame"]="赤の救助隊|Red Rescue Team|빨강 구조대|赤之救助队|赤之救助隊".Split('|'),
        ["bluegame"]="青の救助隊|Blue Rescue Team|파랑 구조대|青之救助队|青之救助隊".Split('|'),
        ["dxgame"]="救助隊DX|Rescue Team DX|구조대 DX|救助队DX|救助隊DX".Split('|'),
        ["inputKind"]="入力の種類|Input type|입력 유형|输入类型|輸入類型".Split('|'),
        ["fileOrFolder"]="青の救助隊の入力を選択してください。はいでファイル、いいえでフォルダを選択します。|Choose Blue input. Yes selects a file, No selects a folder.|청의 입력을 선택하세요. 예는 파일, 아니요는 폴더입니다.|请选择蓝版输入。是选择文件，否选择文件夹。|請選擇藍版輸入。是選擇檔案，否選擇資料夾。".Split('|'),
        ["sourcepanel"]="入出力・基本設定|Input, output and basics|입출력 및 기본 설정|输入输出与基本设置|輸入輸出與基本設定".Split('|'),
        ["options"]="出力オプション・メタデータ|Output options and metadata|출력 옵션 및 메타데이터|输出选项与元数据|輸出選項與中繼資料".Split('|'),
        ["tracks"]="曲の選択|Track selection|곡 선택|曲目选择|曲目選擇".Split('|'),
        ["allselect"]="全選択|Select all|모두 선택|全选|全選".Split('|'),
        ["clear"]="全解除|Clear selection|선택 해제|取消全选|取消全選".Split('|'),
        ["rescan"]="再スキャン|Rescan|다시 검색|重新扫描|重新掃描".Split('|'),
        ["input"]="入力|Input|입력|输入|輸入".Split('|'),
        ["browse"]="参照…|Browse…|찾아보기…|浏览…|瀏覽…".Split('|'),
        ["details"]="音声詳細設定|Audio details|오디오 상세 설정|音频详细设置|音訊詳細設定".Split('|'),
        ["looptab"]="ループ設定|Loop settings|루프 설정|循环设置|循環設定".Split('|'),
        ["start"]="変換開始|Start conversion|변환 시작|开始转换|開始轉換".Split('|'),
        ["log"]="処理ログ|Processing log|처리 로그|处理日志|處理記錄".Split('|'),
        ["custom"]="カスタム入力|Custom entry|직접 입력|自定义输入|自訂輸入".Split('|'),
        ["rate"]="サンプルレート|Sample rate|샘플 레이트|采样率|取樣率".Split('|'),
        ["channels"]="チャンネル|Channels|채널|声道|聲道".Split('|'),
        ["bits"]="ビット深度|Bit depth|비트 깊이|位深度|位元深度".Split('|'),
        ["source"]="元の設定|Source|원본 설정|原始设置|原始設定".Split('|'),
        ["targetmode"]="目標時間|Target duration|목표 시간|目标时长|目標時間".Split('|'),
        ["folderpick"]="フォルダ参照…|Browse folder…|폴더 찾아보기…|浏览文件夹…|瀏覽資料夾…".Split('|'),
        ["evidenceField"]="出典・根拠|Source / evidence|출처 / 근거|来源 / 依据|來源 / 依據".Split('|'),
        ["saveTable"]="曲名対応表を保存|Save track title table|곡명 대응표 저장|保存曲名对照表|儲存曲名對照表".Split('|'),
        ["editTrack"]="選択曲の設定|Track settings|선택곡 설정|所选曲设置|所選曲設定".Split('|'),
        ["previewStop"]="試聴停止|Stop preview|미리 듣기 중지|停止试听|停止試聽".Split('|'),
        ["listen"]="試聴|Preview|미리 듣기|试听|試聽".Split('|'),
        ["coverPreview"]="画像プレビュー|Preview image|이미지 미리 보기|预览图片|預覽圖片".Split('|'),
        ["serial"]="DX は順次処理|DX runs sequentially|DX는 순차 처리|DX 顺序处理|DX 循序處理".Split('|'),
        ["warning"]="赤は mGBA 実録音。DC 除去 5 Hz、SOXR 44.1 kHz。B24J_00 対応。|Red uses mGBA capture, 5 Hz DC removal and SOXR 44.1 kHz. B24J_00 only.|적은 mGBA 녹음, 5 Hz DC 제거 및 SOXR 44.1 kHz입니다. B24J_00 지원.|红版使用 mGBA 录音、5 Hz 去直流和 SOXR 44.1 kHz。支持 B24J_00。|紅版使用 mGBA 錄音、5 Hz 去直流和 SOXR 44.1 kHz。支援 B24J_00。".Split('|'),
        ["targetmin"]="目標時間（分）|Target minutes|목표 시간(분)|目标时间（分钟）|目標時間（分鐘）".Split('|'),
        ["working"]="処理中|Working|처리 중|处理中|處理中".Split('|'),
        ["selectFile"]="入力ファイルを選択|Select input file|입력 파일 선택|选择输入文件|選擇輸入檔案".Split('|')
    };
    public static string Get(string lang,string key)
    {
        int i=Array.IndexOf(Languages.Codes,lang);
        if(key=="composer")return new[]{"作曲者","Composer","작곡가","作曲者","作曲者","Compositeur","Komponist","Compositore","Compositor"}[Math.Clamp(i,0,8)];
        if(key=="restoreTitle")return new[]{"元の曲名に戻す","Restore original title","원래 곡명으로 복원","恢复原曲名","還原原曲名","Restaurer le titre","Originaltitel wiederherstellen","Ripristina titolo","Restaurar título"}[Math.Clamp(i,0,8)];
        if(key=="editTrack")return new[]{"曲名・曲別設定","Title and track settings","곡명 및 곡별 설정","曲名及单曲设置","曲名及單曲設定","Titre et réglages","Titel und Einstellungen","Titolo e impostazioni","Título y ajustes"}[Math.Clamp(i,0,8)];
        if(key=="composerAuto")return new[]{"自動","Automatic","자동","自动","自動","Automatique","Automatisch","Automatico","Automático"}[Math.Clamp(i,0,8)];
        if(key=="composerNone")return new[]{"なし","None","없음","无","無","Aucun","Keine","Nessuno","Ninguno"}[Math.Clamp(i,0,8)];
        if(key=="composerNote")return new[]{"作品全体のクレジットであり、曲別の割当ではありません。DX：飯吉新・石綱淳泰（原作曲）、いとうけいすけ（作曲・編曲）。","Game-level credits, not individual track assignments. DX: Arata Iiyoshi and Atsuhiro Ishizuna (original music), Keisuke Ito (composition/arrangement).","작품 전체의 크레디트이며 곡별 배정이 아닙니다. DX: Arata Iiyoshi, Atsuhiro Ishizuna (원곡), Keisuke Ito (작곡·편곡).","作品整体署名，并非逐曲署名。DX：饭吉新、石纲淳泰（原作曲），Keisuke Ito（作曲、编曲）。","作品整體署名，並非逐曲署名。DX：飯吉新、石綱淳泰（原作曲），Keisuke Ito（作曲、編曲）。","Crédits du jeu, non par piste. DX : Arata Iiyoshi et Atsuhiro Ishizuna (musique originale), Keisuke Ito (composition/arrangement).","Spiel-Credits, keine Zuordnung pro Titel. DX: Arata Iiyoshi und Atsuhiro Ishizuna (Originalmusik), Keisuke Ito (Komposition/Arrangement).","Crediti del gioco, non per brano. DX: Arata Iiyoshi e Atsuhiro Ishizuna (musica originale), Keisuke Ito (composizione/arrangiamento).","Créditos del juego, no por pista. DX: Arata Iiyoshi y Atsuhiro Ishizuna (música original), Keisuke Ito (composición/arreglo)."}[Math.Clamp(i,0,8)];
        if(key=="trackNo")return new[]{"曲順","Track no.","곡 번호","曲序","曲序","N°","Nr.","N.","N.º"}[Math.Clamp(i,0,8)];
        if(key=="transcribed")return new[]{"転写","Transcribed","전사","转写","轉寫","Transcrit","Transkribiert","Trascritto","Transcrito"}[Math.Clamp(i,0,8)];
        if(key=="unused" && i>=0 && i<5)return new[]{"未使用曲を含める","Include unused tracks","미사용 곡 포함","包含未使用曲目","包含未使用曲目"}[i];
        if(i>=5)return ExtraUi.Get(lang,key) ?? (Extra.TryGetValue(key,out var fallback) && fallback.Length>1 ? fallback[1] : Strings.Get("en",key));
        return Extra.TryGetValue(key,out var a) ? a[Math.Clamp(i,0,4)] : Strings.Get(lang,key);
    }
}
