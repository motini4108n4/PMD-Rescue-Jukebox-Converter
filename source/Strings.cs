namespace RedBlue;

public static class Strings
{
    // Columns follow Languages.Codes.
    static readonly Dictionary<string,string[]> Data = new()
    {
        ["open"]="ROM を開く|Open ROM|ROM 열기|打开 ROM|開啟 ROM".Split('|'),
        ["folder"]="展開フォルダ|Extracted folder|추출 폴더|解包文件夹|解包資料夾".Split('|'),
        ["settings"]="設定|Settings|설정|设置|設定".Split('|'),
        ["attach"]="WAV を関連付け|Attach WAV|WAV 연결|关联 WAV|關聯 WAV".Split('|'),
        ["play"]="再生|Play|재생|播放|播放".Split('|'),
        ["stop"]="停止|Stop|중지|停止|停止".Split('|'),
        ["edit"]="照合を編集|Edit match|대조 편집|编辑匹配|編輯比對".Split('|'),
        ["compare"]="赤青を比較|Compare Red/Blue|적·청 비교|比较红蓝|比較紅藍".Split('|'),
        ["export"]="選択を出力|Export selected|선택 내보내기|导出所选|匯出所選".Split('|'),
        ["all"]="表示中を出力|Export visible|표시 항목 내보내기|导出显示项|匯出顯示項".Split('|'),
        ["filter"]="赤は player 0 のみ|Red player 0 only|적 player 0만|红仅 player 0|紅僅 player 0".Split('|'),
        ["table"]="照合表を保存|Save table|대조표 저장|保存对照表|儲存對照表".Split('|'),
        ["game"]="作品|Game|작품|版本|版本".Split('|'),
        ["id"]="内部 ID|Internal ID|내부 ID|内部 ID|內部 ID".Split('|'),
        ["title"]="曲名|Title|곡명|曲名|曲名".Split('|'),
        ["format"]="形式|Format|형식|格式|格式".Split('|'),
        ["status"]="照合状態|Match status|대조 상태|匹配状态|比對狀態".Split('|'),
        ["evidence"]="根拠|Evidence|근거|依据|依據".Split('|'),
        ["audio"]="WAV|WAV|WAV|WAV|WAV".Split('|'),
        ["ui"]="UI 言語|UI language|UI 언어|界面语言|介面語言".Split('|'),
        ["lang"]="曲名言語|Title language|곡명 언어|曲名语言|曲名語言".Split('|'),
        ["out"]="出力先|Output folder|출력 폴더|输出目录|輸出資料夾".Split('|'),
        ["ff"]="FFmpeg 実行ファイル|FFmpeg executable|FFmpeg 실행 파일|FFmpeg 程序|FFmpeg 執行檔".Split('|'),
        ["tag"]="tag-cli 実行ファイル|tag-cli executable|tag-cli 실행 파일|tag-cli 程序|tag-cli 執行檔".Split('|'),
        ["vg"]="VG Music Studio 実行ファイル|VG Music Studio executable|VG Music Studio 실행 파일|VG Music Studio 程序|VG Music Studio 執行檔".Split('|'),
        ["mg"]="mGBA 実行ファイル|mGBA executable|mGBA 실행 파일|mGBA 程序|mGBA 執行檔".Split('|'),
        ["album"]="アルバム|Album|앨범|专辑|專輯".Split('|'),
        ["artist"]="アーティスト|Artist|아티스트|艺术家|藝術家".Split('|'),
        ["genre"]="ジャンル|Genre|장르|流派|類型".Split('|'),
        ["cover"]="カバー画像|Cover image|표지 이미지|封面图片|封面圖片".Split('|'),
        ["loop"]="ループ方式|Loop mode|루프 방식|循环模式|循環模式".Split('|'),
        ["repeat"]="再生回数|Passes|재생 횟수|播放次数|播放次數".Split('|'),
        ["fade"]="フェード秒数|Fade seconds|페이드 초|淡出秒数|淡出秒數".Split('|'),
        ["workers"]="並列数|Workers|병렬 수|并行数|平行數".Split('|'),
        ["save"]="保存|Save|저장|保存|儲存".Split('|'),
        ["cancel"]="キャンセル|Cancel|취소|取消|取消".Split('|'),
        ["source"]="出典・根拠|Source / evidence|출처 / 근거|来源 / 依据|來源 / 依據".Split('|'),
        ["loopstart"]="ループ開始秒（空欄は自動）|Loop start seconds (blank = auto)|루프 시작 초 (빈칸 자동)|循环起点秒（空白自动）|循環起點秒（空白自動）".Split('|'),
        ["vgopen"]="VG Studio を開く|Open VG Studio|VG Studio 열기|打开 VG Studio|開啟 VG Studio".Split('|'),
        ["mgopen"]="mGBA を開く|Open mGBA|mGBA 열기|打开 mGBA|開啟 mGBA".Split('|'),
        ["ready"]="準備完了|Ready|준비 완료|就绪|就緒".Split('|'),
        ["confirmed"]="確定|Confirmed|확정|已确认|已確認".Split('|'),
        ["estimated"]="推定|Estimated|추정|推定|推定".Split('|'),
        ["unmatched"]="未照合|Unmatched|미대조|未匹配|未比對".Split('|'),
        ["error"]="エラー|Error|오류|错误|錯誤".Split('|'),
        ["original"]="元の音声|Original|원본|原始音频|原始音訊".Split('|'),
        ["note"]="備考|Notes|메모|备注|備註".Split('|'),
        ["common"]="共通|Common|공통|通用|共通".Split('|'),
        ["pertrack"]="曲別|Per track|곡별|逐曲|逐曲".Split('|'),
        ["render"]="VG WAV を生成|Render VG WAV|VG WAV 생성|生成 VG WAV|產生 VG WAV".Split('|'),
        ["preview"]="30秒試聴|30s preview|30초 미리 듣기|试听 30 秒|試聽 30 秒".Split('|'),
        ["alternate"]="比較用 WAV|Alternate WAV|비교 WAV|备用 WAV|比較用 WAV".Split('|'),
        ["reference"]="曲名資料の候補|Title references|곡명 참고 자료|曲名参考|曲名參考".Split('|'),
        ["candidate"]="推定候補|Candidate|추정 후보|推定候选|推定候選".Split('|'),
        ["target"]="目標秒数|Target seconds|목표 초|目标秒数|目標秒數".Split('|'),
    };
    public static string Get(string lang,string key)
    {
        if(!Data.TryGetValue(key,out var row)) return key;
        int i=Array.IndexOf(Languages.Codes,lang); return row.Length>i && i>=0 ? row[i] : row[0];
    }
}
