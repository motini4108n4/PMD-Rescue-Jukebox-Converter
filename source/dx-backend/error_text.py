"""Localized messages for errors produced by the DX reader and converter."""
MESSAGES={
 'fsb':('FSB5 ヘッダーまたはデータが無効です','Invalid or unsupported FSB5 data','FSB5 헤더 또는 데이터가 잘못되었습니다','FSB5 标头或数据无效','FSB5 標頭或資料無效'),
 'clip':('AudioClip またはリソースを読み込めません','Cannot read the AudioClip or resource','AudioClip 또는 리소스를 읽을 수 없습니다','无法读取 AudioClip 或资源','無法讀取 AudioClip 或資源'),
 'loop':('ループ点が不明か、音声の範囲外です。元の音声を選択してください','Loop points are unknown or outside the audio. Select original audio.','루프 지점을 알 수 없거나 오디오 범위를 벗어났습니다. 원본 오디오를 선택하세요','循环点未知或超出音频范围。请选择原始音频','循環點未知或超出音訊範圍。請選擇原始音訊'),
 'settings':('設定値が無効です','Invalid settings','설정값이 올바르지 않습니다','设置值无效','設定值無效'),
 'input':('入力フォルダがありません','Input folder does not exist','입력 폴더가 없습니다','输入文件夹不存在','輸入資料夾不存在'),
 'output':('出力先は入力フォルダと RomFS の外に指定してください','Choose an output outside the input folder and RomFS','입력 폴더 및 RomFS 밖에 출력하세요','请选择输入文件夹和 RomFS 以外的输出位置','請選擇輸入資料夾和 RomFS 以外的輸出位置'),
 'tool':('変換ツールが見つかりません','A conversion tool is missing','변환 도구를 찾을 수 없습니다','找不到转换工具','找不到轉換工具'),
 'format':('対応していない音声形式です','Unsupported audio format','지원하지 않는 오디오 형식입니다','不支持的音频格式','不支援的音訊格式'),
 'sidecar':('ループ設定ファイルが無効です','Invalid loop sidecar','루프 설정 파일이 잘못되었습니다','循环设置文件无效','循環設定檔無效'),
 'decode':('復号後の音声形式が一致しません','Decoded audio does not match the source','디코딩된 오디오가 원본과 다릅니다','解码后的音频与原始格式不符','解碼後的音訊與原始格式不符'),
}
PATTERNS={
 'fsb':('FSB5 header','FSB5 version','FSB5 resource','FSB5 sample header','FSB5 chunk'),
 'clip':('Invalid subsound index','AudioClip not found'),
 'loop':('Loop points are unknown','Loop points do not fit'),
 'settings':('Invalid loop mode','Invalid loop settings','Invalid overrides'),
 'input':('Input folder does not exist',),
 'output':('Output must be outside','Output cannot be inside','Output folder is empty'),
 'tool':('vgmstream-cli.exe not found','ffmpeg.exe not found'),
 'format':('Unsupported AudioClip resource','Unsupported output format','Multiple FSB subsounds',
           'Only single-sample FSB','Expected PCM16 WAV'),
 'sidecar':('Invalid sidecar',),
 'decode':('Decoded sample rate differs','Decoded channels differ','Truncated WAV'),
}
def translate(detail,code):
    index={'ja':0,'en':1,'ko':2,'zh-CN':3,'zh-TW':4}.get(code,1)
    for key,patterns in PATTERNS.items():
        if any(p in str(detail) for p in patterns):return MESSAGES[key][index]
    return str(detail)
