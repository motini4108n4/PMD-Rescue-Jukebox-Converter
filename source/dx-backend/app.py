from __future__ import annotations
import json
import os
import queue
import threading
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
from pathlib import Path
import audio
import pipeline
import ffmpeg_tools as ff
import language
import naming
import error_text

GUI_LANGS={'ja':'日本語','en':'English','ko':'한국어','zh-CN':'简体中文','zh-TW':'繁體中文'}
TITLE_LANGS={**GUI_LANGS,'fr':'Français','de':'Deutsch','it':'Italiano','es':'Español'}
MODES={'original':'元の音声','expand':'イントロ＋ループ','loop_only':'ループ部分のみ'}
STATES={'loop':'ループあり','once':'単発','unknown':'不明'}
SOURCES={'official':'公式名','reference':'参考名','unmatched':'未照合'}

def load_data(name):
    return json.loads((pipeline.resource_dir()/name).read_text(encoding='utf8'))

class App:
    def __init__(self,root):
        self.root=root
        root.title('Rescue Team DX OST Tool')
        root.geometry('1120x850');root.minsize(850,650)
        self.catalog=load_data('catalog.json');self.states=load_data('script_states.json')
        self.settings=language.load_user_settings()
        preferred=language.windows_preferred_language()
        self.gui_code=self.settings.get('gui_language',preferred)
        if self.gui_code not in GUI_LANGS:self.gui_code=preferred
        self.title_code=self.settings.get('track_language',preferred)
        if self.title_code not in TITLE_LANGS:self.title_code=preferred
        self.input=tk.StringVar(value=str(pipeline.exe_dir()/'ab'))
        self.output=tk.StringVar(value=str(pipeline.exe_dir()/'converted'))
        self.gui_lang=tk.StringVar(value=GUI_LANGS[self.gui_code])
        self.title_lang=tk.StringVar(value=TITLE_LANGS[self.title_code])
        self.fmt=tk.StringVar(value=self.settings.get('format','FLAC'))
        if self.fmt.get() not in ff.FORMATS:self.fmt.set('FLAC')
        self.rate=tk.StringVar(value='source');self.channels=tk.StringVar(value='source')
        self.depth=tk.StringVar(value='16');self.flac=tk.StringVar(value='5')
        self.bitrate=tk.StringVar(value='320');self.mp3mode=tk.StringVar(value='cbr')
        self.mode=tk.StringVar(value='original')
        self.passes=tk.StringVar(value='2');self.fade=tk.StringVar(value='5')
        self.seam=tk.StringVar(value='0');self.minutes=tk.StringVar(value='0')
        self.artist=tk.StringVar(value=self.settings.get('artist','noisycroak'))
        self.album=tk.StringVar(value=self.settings.get('album','ポケモン不思議のダンジョン 救助隊DX'))
        self.composer=tk.StringVar(value=self.settings.get('composer',''))
        self.genre=tk.StringVar(value=self.settings.get('genre','Soundtrack'))
        self.cover=tk.StringVar(value='');self.overwrite=tk.BooleanVar(value=False)
        self.overrides=self.settings.get('overrides',{})
        if not isinstance(self.overrides,dict):self.overrides={}
        self.events=queue.Queue();self.scan_stop=threading.Event();self.stop=threading.Event()
        self.generation=0;self.rows=[];self.busy=False;self.pending=None;self.closing=False
        self.catalog_text={k:load_data('locales/'+k+'.json') for k in GUI_LANGS}
        self.status=tk.StringVar()
        self.build()
        self.input.trace_add('write',self.input_changed)
        root.protocol('WM_DELETE_WINDOW',self.close)
        root.after(100,self.poll);root.after(100,self.start_scan)

    def tr(self,key):
        return self.catalog_text[self.gui_code].get(key,key)

    def build(self):
        for child in self.root.winfo_children():child.destroy()
        t=self.tr
        frame=ttk.Frame(self.root,padding=10);frame.pack(fill='both',expand=True)
        frame.columnconfigure(0,weight=1);frame.rowconfigure(5,weight=3);frame.rowconfigure(7,weight=1)
        head=ttk.Frame(frame);head.grid(row=0,column=0,sticky='ew',pady=3)
        ttk.Label(head,text=t('救助隊DX OST Tool'),font=('Segoe UI',17,'bold')).pack(side='left')
        ttk.Label(head,text=t('表示言語')).pack(side='left',padx=(22,4))
        box=ttk.Combobox(head,textvariable=self.gui_lang,values=list(GUI_LANGS.values()),state='readonly',width=12)
        box.pack(side='left');box.bind('<<ComboboxSelected>>',self.switch_language)
        ttk.Label(head,text=t('曲名の言語')).pack(side='left',padx=(15,4))
        box=ttk.Combobox(head,textvariable=self.title_lang,values=list(TITLE_LANGS.values()),state='readonly',width=13)
        box.pack(side='left');box.bind('<<ComboboxSelected>>',self.switch_title)
        source=ttk.LabelFrame(frame,text=t('入出力・基本設定'),padding=6)
        source.grid(row=1,column=0,sticky='ew',pady=3);source.columnconfigure(1,weight=1)
        for i,(label,var,fn) in enumerate((('入力フォルダ',self.input,self.browse_input),
                                           ('出力フォルダ',self.output,self.browse_output))):
            ttk.Label(source,text=t(label),width=17).grid(row=i,column=0,sticky='w',padx=4,pady=2)
            ttk.Entry(source,textvariable=var).grid(row=i,column=1,sticky='ew',padx=4)
            ttk.Button(source,text=t('フォルダ選択'),command=fn).grid(row=i,column=2,padx=4)
        adv=ttk.LabelFrame(frame,text=t('音声詳細設定'),padding=6)
        adv.grid(row=2,column=0,sticky='ew',pady=3)
        source_labels=[v.get('元のレート (source)') for v in self.catalog_text.values()]
        channel_labels=[v.get('元のチャンネル (source)') for v in self.catalog_text.values()]
        if self.rate.get() in ['source',*source_labels]:self.rate.set(t('元のレート (source)'))
        if self.channels.get() in ['source',*channel_labels]:self.channels.set(t('元のチャンネル (source)'))
        specs=[('出力形式',self.fmt,list(ff.FORMATS)),('サンプルレート',self.rate,[t('元のレート (source)'),'44100','48000']),
               ('チャンネル',self.channels,[t('元のチャンネル (source)'),'1','2']),('ビット深度',self.depth,['16','24','32']),
               ('FLAC圧縮レベル',self.flac,list(map(str,range(9)))),
               ('MP3ビットレート',self.bitrate,['128','192','256','320']),
               ('MP3モード',self.mp3mode,['cbr','vbr2','vbr4'])]
        for i,(label,var,values) in enumerate(specs):
            r,c=divmod(i,4);adv.columnconfigure(c,weight=1)
            ttk.Label(adv,text=t(label)).grid(row=r*2,column=c,sticky='w',padx=4)
            ttk.Combobox(adv,textvariable=var,values=values,state='readonly',width=15).grid(row=r*2+1,column=c,sticky='ew',padx=4,pady=1)
        opt=ttk.LabelFrame(frame,text=t('出力オプション・メタデータ'),padding=6)
        opt.grid(row=3,column=0,sticky='ew',pady=3)
        for i,(label,var) in enumerate((('アーティスト',self.artist),('アルバム',self.album),
                                        ('作曲者',self.composer),('ジャンル',self.genre))):
            opt.columnconfigure(i,weight=1)
            ttk.Label(opt,text=t(label)).grid(row=0,column=i,sticky='w',padx=4)
            ttk.Entry(opt,textvariable=var,width=18).grid(row=1,column=i,sticky='ew',padx=4)
        ttk.Label(opt,text=t('カバー画像（任意）')).grid(row=2,column=0,sticky='w',padx=4)
        ttk.Entry(opt,textvariable=self.cover).grid(row=2,column=1,columnspan=2,sticky='ew',padx=4)
        ttk.Button(opt,text=t('参照…'),command=self.browse_cover).grid(row=2,column=3,sticky='w')
        ttk.Checkbutton(opt,text=t('上書きを許可'),variable=self.overwrite).grid(row=3,column=0,sticky='w')
        loop=ttk.LabelFrame(frame,text=t('ループ設定'),padding=6)
        loop.grid(row=4,column=0,sticky='ew',pady=3)
        self.mode_labels={k:t(v) for k,v in MODES.items()}
        self.mode_display=tk.StringVar(value=self.mode_labels[self.mode.get()])
        ttk.Label(loop,text=t('ループモード')).grid(row=0,column=0,sticky='w')
        bx=ttk.Combobox(loop,textvariable=self.mode_display,values=list(self.mode_labels.values()),state='readonly',width=21)
        bx.grid(row=1,column=0,sticky='ew',padx=4)
        bx.bind('<<ComboboxSelected>>',lambda e:self.mode.set(next(k for k,v in self.mode_labels.items() if v==self.mode_display.get())))
        for i,(label,var) in enumerate((('ループ回数（合計パス数）',self.passes),('フェードアウト（秒）',self.fade),
                                       ('クロスフェード（ミリ秒）',self.seam),('目標再生時間（分）',self.minutes)),1):
            ttk.Label(loop,text=t(label)).grid(row=0,column=i,sticky='w',padx=4)
            ttk.Entry(loop,textvariable=var,width=8).grid(row=1,column=i,sticky='w',padx=4)
            loop.columnconfigure(i,weight=1)
        tracks=ttk.LabelFrame(frame,text=t('曲の選択'),padding=5)
        tracks.grid(row=5,column=0,sticky='nsew',pady=3)
        tracks.columnconfigure(0,weight=1);tracks.rowconfigure(0,weight=1)
        cols=('title','id','state','source','rate')
        self.tree=ttk.Treeview(tracks,columns=cols,show='headings',selectmode='extended',height=7)
        for key,label,width in zip(cols,('曲名','内部ID','ループ','曲名の根拠','サンプルレート'),(250,250,90,95,90)):
            self.tree.heading(key,text=t(label));self.tree.column(key,width=width,stretch=key in ('title','id'))
        self.tree.grid(row=0,column=0,sticky='nsew')
        scroll=ttk.Scrollbar(tracks,orient='vertical',command=self.tree.yview)
        scroll.grid(row=0,column=1,sticky='ns');self.tree.configure(yscrollcommand=scroll.set)
        bar=ttk.Frame(tracks);bar.grid(row=1,column=0,sticky='ew',pady=3)
        for label,fn in (('全選択',lambda:self.tree.selection_set(self.tree.get_children())),
                         ('全解除',lambda:self.tree.selection_remove(self.tree.selection())),
                         ('再スキャン',self.start_scan),('選択曲の設定…',self.track_settings)):
            ttk.Button(bar,text=t(label),command=fn).pack(side='left',padx=2)
        self.status.set(t('状態'))
        action=ttk.Frame(frame);action.grid(row=6,column=0,sticky='ew',pady=4)
        self.start_button=ttk.Button(action,text=t('変換開始'),command=self.start_convert)
        self.start_button.pack(side='left')
        ttk.Button(action,text=t('停止'),command=self.stop.set).pack(side='left',padx=4)
        ttk.Label(action,textvariable=self.status).pack(side='left',padx=8)
        self.progress=ttk.Progressbar(action,mode='determinate');self.progress.pack(side='right',fill='x',expand=True,padx=8)
        logf=ttk.LabelFrame(frame,text=t('処理ログ'),padding=4)
        logf.grid(row=7,column=0,sticky='nsew',pady=3);logf.columnconfigure(0,weight=1);logf.rowconfigure(0,weight=1)
        self.log=tk.Text(logf,height=5,wrap='word',font=('Segoe UI',9))
        self.log.grid(row=0,column=0,sticky='nsew')
        sc=ttk.Scrollbar(logf,command=self.log.yview);sc.grid(row=0,column=1,sticky='ns')
        self.log.configure(yscrollcommand=sc.set)
        ttk.Button(logf,text=t('ログを保存'),command=self.save_log).grid(row=1,column=0,sticky='e')
        self.populate()
        if self.busy:self.start_button.configure(state='disabled')

    def populate(self):
        self.tree.delete(*self.tree.get_children())
        for i,c in enumerate(self.rows):
            entry=self.catalog.get(c.id,{})
            title=entry.get('names',{}).get(self.title_code) or c.id
            source=entry.get('name_source','unmatched') if self.title_code in entry.get('names',{}) else 'unmatched'
            self.tree.insert('','end',iid=str(i),values=(title,c.id,self.tr(STATES[c.loop_state]),
                self.tr(SOURCES[source]),str(c.rate or '—')))

    def switch_language(self,_=None):
        selected=self.tree.selection()
        text=self.log.get('1.0','end')
        self.gui_code=next(k for k,v in GUI_LANGS.items() if v==self.gui_lang.get())
        self.save_settings();self.build()
        self.tree.selection_set(selected)
        self.log.insert('end',text)
    def switch_title(self,_=None):
        self.title_code=next(k for k,v in TITLE_LANGS.items() if v==self.title_lang.get())
        self.save_settings();self.populate()
    def browse_input(self):
        p=filedialog.askdirectory(initialdir=self.input.get() if Path(self.input.get()).is_dir() else None)
        if p:self.input.set(p)
    def browse_output(self):
        p=filedialog.askdirectory(initialdir=self.output.get() if Path(self.output.get()).is_dir() else None)
        if p:self.output.set(p)
    def browse_cover(self):
        p=filedialog.askopenfilename(filetypes=[('Images','*.png *.jpg *.jpeg'),('All files','*.*')])
        if p:self.cover.set(p)
    def input_changed(self,*_):
        self.scan_stop.set();self.generation+=1;self.rows=[]
        if hasattr(self,'tree'):self.populate()
        if self.pending:self.root.after_cancel(self.pending)
        self.pending=self.root.after(700,self.start_scan)
    def start_scan(self):
        if self.busy:return
        if self.pending:
            self.root.after_cancel(self.pending);self.pending=None
        self.scan_stop.set();self.scan_stop=threading.Event();stop=self.scan_stop
        self.generation+=1;gen=self.generation
        folder=self.input.get();self.rows=[];self.populate()
        if not Path(folder).is_dir():
            self.status.set(self.tr('入力フォルダがありません'));return
        self.status.set(self.tr('読み込み中'))
        def work():
            try:
                rows=audio.scan(folder,stop,lambda p,e:self.events.put(('scan_error',gen,(p,e))),self.states)
                self.events.put(('rows',gen,rows))
            except Exception as e:self.events.put(('scan_error',gen,(folder,str(e))))
        threading.Thread(target=work,daemon=True).start()
    def say(self,s):
        self.log.insert('end',str(s)+'\n');self.log.see('end')
    def track_settings(self):
        ids=self.tree.selection()
        if not ids:return
        c=self.rows[int(ids[0])]
        win=tk.Toplevel(self.root);win.title(self.tr('選択曲の設定…'));win.transient(self.root)
        ttk.Label(win,text=c.id).pack(padx=15,pady=8)
        value=tk.StringVar(value=str(self.overrides.get(c.id,self.passes.get())))
        ttk.Label(win,text=self.tr('曲別ループ回数')).pack()
        ttk.Spinbox(win,from_=1,to=32,textvariable=value,width=8).pack(pady=4)
        def save():
            try:
                n=int(value.get())
                if not 1<=n<=32:raise ValueError()
            except ValueError:
                messagebox.showerror('',self.tr('設定値が無効です'),parent=win);return
            for i in ids:self.overrides[self.rows[int(i)].id]=n
            self.save_settings();win.destroy()
        def clear():
            for i in ids:self.overrides.pop(self.rows[int(i)].id,None)
            self.save_settings();win.destroy()
        ttk.Button(win,text=self.tr('保存'),command=save).pack(pady=3)
        ttk.Button(win,text=self.tr('共通設定に戻す'),command=clear).pack(pady=3)
        ttk.Button(win,text=self.tr('キャンセル'),command=win.destroy).pack(pady=3)
        win.grab_set()
    def start_convert(self):
        ids=self.tree.selection()
        if self.busy:return
        if not ids:messagebox.showinfo('',self.tr('曲を選択してください'));return
        try:
            opts={'input':self.input.get(),'format':self.fmt.get(),'mode':self.mode.get(),
                'passes':int(self.passes.get()),'fade':float(self.fade.get()),'seam':float(self.seam.get()),
                'minutes':float(self.minutes.get()),'track_language':self.title_code,
                'artist':self.artist.get(),'album':self.album.get(),'composer':self.composer.get(),
                'genre':self.genre.get(),'cover':self.cover.get(),'overwrite':self.overwrite.get(),
                'audio_settings':{'sample_rate':int(self.rate.get()) if self.rate.get().isdigit() else None,
                'channels':int(self.channels.get()) if self.channels.get().isdigit() else None,
                'bit_depth':int(self.depth.get()),'flac_level':int(self.flac.get()),
                'mp3_bitrate':int(self.bitrate.get()),'mp3_mode':self.mp3mode.get()}}
            if not 1<=opts['passes']<=32 or not 0<=opts['fade']<=60 or not 0<=opts['seam']<=2000 or not 0<=opts['minutes']<=1440:
                raise ValueError()
            out=pipeline.check_output(opts['input'],self.output.get())
            if opts['cover'] and not Path(opts['cover']).is_file():raise ValueError()
        except (ValueError,OSError) as e:
            messagebox.showerror('',self.tr('設定値が無効です')+'\n'+error_text.translate(e,self.gui_code));return
        rows=[self.rows[int(i)] for i in ids];overrides=dict(self.overrides)
        self.stop.clear();self.busy=True;self.start_button.configure(state='disabled')
        self.progress.configure(maximum=len(rows),value=0);self.status.set(self.tr('処理中'))
        self.save_settings()
        def work():
            for n,c in enumerate(rows,1):
                if self.stop.is_set():break
                try:
                    local=dict(opts)
                    if c.id in overrides:local['passes']=int(overrides[c.id]);local['minutes']=0
                    target=pipeline.convert(c,out,local,self.catalog,self.stop)
                    self.events.put(('log',0,'OK '+str(target)))
                except InterruptedError:break
                except FileExistsError as e:self.events.put(('skip',0,str(e)))
                except Exception as e:self.events.put(('failure',0,c.id+': '+str(e)))
                self.events.put(('progress',0,n))
            self.events.put(('done',0,self.stop.is_set()))
        threading.Thread(target=work,daemon=True).start()
    def poll(self):
        try:
            while True:
                kind,gen,val=self.events.get_nowait()
                if kind in ('rows','scan_error') and gen!=self.generation:continue
                if kind=='rows':
                    self.rows=val;self.populate();self.status.set(str(len(val))+' '+self.tr('曲名'))
                elif kind=='scan_error':self.say(self.tr('読み込み失敗')+' '+val[0]+' '+error_text.translate(val[1],self.gui_code))
                elif kind=='log':self.say(val)
                elif kind=='skip':self.say(self.tr('出力済みのためスキップ')+' '+val)
                elif kind=='failure':
                    id,sep,detail=val.partition(': ')
                    self.say(self.tr('変換失敗')+' '+id+' '+error_text.translate(detail if sep else val,self.gui_code))
                elif kind=='progress':self.progress.configure(value=val)
                elif kind=='done':
                    self.busy=False;self.start_button.configure(state='normal')
                    self.status.set(self.tr('中断しました' if val else '完了'));self.say(self.status.get())
                    if self.closing:self.root.destroy();return
        except queue.Empty:pass
        self.root.after(100,self.poll)
    def save_log(self):
        p=filedialog.asksaveasfilename(defaultextension='.txt')
        if p:
            try:
                dest=pipeline.check_output(self.input.get(),p)
                dest.write_text(self.log.get('1.0','end'),encoding='utf8')
            except (ValueError,OSError) as e:messagebox.showerror('',str(e))
    def save_settings(self):
        data={'gui_language':self.gui_code,'track_language':self.title_code,'format':self.fmt.get(),
              'artist':self.artist.get(),'album':self.album.get(),'composer':self.composer.get(),
              'genre':self.genre.get(),'overrides':self.overrides}
        try:
            p=Path(language.settings_path());p.parent.mkdir(parents=True,exist_ok=True)
            temp=p.with_suffix('.tmp');temp.write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf8')
            os.replace(temp,p)
        except OSError as e:self.say(str(e))
    def close(self):
        self.stop.set();self.scan_stop.set();self.save_settings()
        self.closing=True
        if not self.busy:self.root.destroy()

def main():
    root=tk.Tk();App(root);root.mainloop()
if __name__=='__main__':main()
