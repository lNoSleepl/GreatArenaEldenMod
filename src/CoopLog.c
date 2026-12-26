// Great Battle, cooperative profiles only. No save, network or input access.
// ER 2.7.2.0: veeenu/eldenring-practice-tool, codegen/base_addresses.rs.
// Event group layout: vswarte/eldenring-rs, cs/event_flag.rs and MSVC 2015 DLMap.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <winver.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>

typedef struct { BYTE persistent[125], scene[125]; } Flags;
static int read_local(uintptr_t p,void *dst,size_t len) {
    SIZE_T got=0;
    return p>=65536 && ReadProcessMemory(GetCurrentProcess(),(void*)p,dst,len,&got) && got==len;
}
static uintptr_t pointer(uintptr_t p) {
    uintptr_t v=0;
    return read_local(p,&v,sizeof v)?v:0;
}
static int block(uintptr_t manager,unsigned key,BYTE *out) {
    uint32_t info[3];
    if(!read_local(manager+0x1c,info,sizeof info) || info[0]!=1000 || info[1]!=125) return 0;
    uintptr_t head=pointer(manager+0x38);
    if(!head)return 0;
    uintptr_t node=pointer(head+8);
    for(int depth=0;node && node!=head && depth<48;depth++) {
        uint32_t id,mode;
        if(!read_local(node+0x20,&id,4))return 0;
        if(key!=id) { node=pointer(node+(key<id?0:16)); continue; }
        if(!read_local(node+0x28,&mode,4))return 0;
        uintptr_t data=0;
        if(mode==1) {
            uint32_t index;
            if(!read_local(node+0x30,&index,4) || index>=info[2])return 0;
            uintptr_t base=pointer(manager+0x28);
            if(!base)return 0;
            data=base+(uintptr_t)index*125;
        } else if(mode==2) data=pointer(node+0x30);
        return read_local(data,out,125);
    }
    return 0;
}
static unsigned bit(const BYTE *p,int n){return (p[n/8]>>(7-n%8))&1;}
static unsigned bits(const BYTE *p,int first,int n) {
    unsigned value=0;
    for(int j=0;j<n;j++) value|=bit(p,first+j)<<j;
    return value;
}
// 0 = no signal, -1 = conflicting signals. Wave progress uses highest latched bit.
static int selection(const BYTE *p,int start,int count,int progress){
    int value=0;
    for(int j=0;j<count;j++) if(bit(p,start+j)){
        if(value && !progress)return -1;
        value=j+1;
    }
    return value;
}
static void describe(const Flags *f,char *line,size_t cap,int *arena,int *wave) {
    const BYTE *p=f->persistent,*s=f->scene;
    char key[5]={0};
    for(int j=0;j<4;j++){
        int digit=selection(p,610+8*j,8,0);
        key[j]=digit>0?'0'+digit-1:digit?'!':'-';
    }
    int t=selection(s,640,8,0), w=selection(s,690,15,1);
    *arena=t; *wave=w;
    int i=w>0?w-1:0;
    const char *role=bit(s,631)?(bit(s,630)?"host":"guest"):"unknown";
    const char *stage=bit(s,632)?"hub":!bit(s,631)?"loading":
        bit(s,636)?"return":bit(p,595)?"timeout":!bit(s,633)?"arrival":
        !w?"ready":bit(s,750+i)?"cleared":bit(s,735+i)?"ai_sent":
        bit(s,720+i)?"reveal":bit(s,705+i)?"preload":"selection";
    snprintf(line,cap,
        "run=%s role=%s arena=%d wave=%d stage=%s active=%d expectedGuests=%d countOK=%u zoneOK=%u confirming=%u ready=%u "
        "players=%d variant=%d formation=%d reveal=%u spawned=%03X loaded=%03X combat=%03X "
        "bossPhase=%X complete=%u cleared=%d timeout=%u memory=%u shard=%u insured=%u "
        "retreat=%u awardSent=%u return=%u lastStand=%u wiped=%u death=%u hubReady=%u rewardWave=%d finalClear=%u retired=%u path=%s courtTalk=%u courtReturn=%u arrivalRequest=%u arrivalReplies=%X",
        key,role,t,w,stage,selection(p,410,8,0),bit(s,630)?selection(p,592,3,1):-1,bit(s,637),bit(s,638),bit(s,639),bit(p,596),
        w?selection(s,900+4*i,4,0):0,w?selection(s,340+3*i,3,0):0,w?selection(s,200+9*i,9,0):0,
        w?bit(s,510+i):0,bits(s,540,12),bits(s,552,12),bits(s,564,12),
        bits(s,975,4),w?bit(s,960+i):0,selection(p,420,15,1),bit(p,595),bit(s,634),bit(s,635),
        bit(p,551),bit(p,550),bit(p,597),bit(s,636),bit(p,556),bit(p,552),bit(p,444),bit(s,428),selection(p,476,15,1),bit(p,455),bit(p,554),
        t==1?"court":t<1?"none":bit(p,646)?"ash":"memory",bit(p,648),bit(p,649),bit(s,883),bits(s,884,3));
}
// One atomic snapshot per sample. No graphics calls, window handles or pointers
// cross the process boundary. Zero counts mean the launcher should hide the HUD.
static unsigned counter(const Flags *f){
    const BYTE *p=f->persistent,*s=f->scene;
    if(!bits(p,410,8)||bit(p,444)||bit(p,455)||bit(p,550)||bit(p,552))return 0;
    unsigned total=0,alive=0;
    for(int i=0;i<13;i++)if(bit(s,770+i)){
        ++total;
        if(!bit(s,783+i))++alive;
    }
    return (total<<8)|alive;
}
// Keep the named section handle until process exit. A mapped view alone
// can remain usable locally while the launcher can no longer open its name.
static HANDLE counter_mapping;
static volatile LONG64 *counter_view(void){
    WCHAR name[80];
    swprintf_s(name,80,L"Local\\GreatBattle.Counter.1.%lu",GetCurrentProcessId());
    HANDLE mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,NULL,PAGE_READWRITE,0,8,name);
    if(!mapping)return NULL;
    volatile LONG64 *view=(volatile LONG64*)MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,8);
    if(view)counter_mapping=mapping;
    else CloseHandle(mapping);
    return view;
}
static void publish(volatile LONG64 *view,unsigned value){
    if(view)InterlockedExchange64(view,((uint64_t)GetTickCount()<<32)|0x47420000u|value);
}
#ifndef LOG_TEST
static int supported(void){
    WCHAR exe[MAX_PATH];
    DWORD size=GetModuleFileNameW(NULL,exe,MAX_PATH);
    if(!size || size>=MAX_PATH)return 0;
    size=GetFileVersionInfoSizeW(exe,NULL);
    if(!size || size>4194304)return 0;
    void *buf=HeapAlloc(GetProcessHeap(),0,size);
    if(!buf)return 0;
    VS_FIXEDFILEINFO *ver=NULL;
    UINT len=0;
    int ok=GetFileVersionInfoW(exe,0,size,buf) && VerQueryValueW(buf,L"\\",(void**)&ver,&len)
        && len>=sizeof(*ver) && ver->dwFileVersionMS==0x20007 && ver->dwFileVersionLS==0x20000;
    HeapFree(GetProcessHeap(),0,buf);
    return ok;
}
#endif
static HANDLE new_log(void){
    WCHAR path[MAX_PATH];
    DWORD n=GetEnvironmentVariableW(L"LOCALAPPDATA",path,MAX_PATH);
    if(!n || n>MAX_PATH-90)return INVALID_HANDLE_VALUE;
    wcscat(path,L"\\GreatBattle");
    CreateDirectoryW(path,NULL);
    wcscat(path,L"\\logs");
    CreateDirectoryW(path,NULL);
    SYSTEMTIME t;
    GetSystemTime(&t);
    n=(DWORD)wcslen(path);
    swprintf(path+n,MAX_PATH-n,L"\\coop-%04u%02u%02u-%02u%02u%02u-%03u-%lu.log",
        t.wYear,t.wMonth,t.wDay,t.wHour,t.wMinute,t.wSecond,t.wMilliseconds,GetCurrentProcessId());
    return CreateFileW(path,GENERIC_WRITE,FILE_SHARE_READ,NULL,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,NULL);
}
static int append(HANDLE file,ULONGLONG elapsed,ULONGLONG wave_ms,const char *mode,const char *state){
    SYSTEMTIME t;
    GetSystemTime(&t);
    char line[1200];
    int n=snprintf(line,sizeof line,"%04u-%02u-%02uT%02u:%02u:%02u.%03uZ ms=%llu waveMs=%llu mode=%s %s\r\n",
        t.wYear,t.wMonth,t.wDay,t.wHour,t.wMinute,t.wSecond,t.wMilliseconds,elapsed,wave_ms,mode,state);
    DWORD written;
    return n>0 && n<(int)sizeof line && WriteFile(file,line,n,&written,NULL) && written==(DWORD)n;
}
#ifndef LOG_TEST
static DWORD WINAPI monitor(void *unused) {
    HANDLE file=new_log();
    if(!supported()){
        if(file!=INVALID_HANDLE_VALUE){
            append(file,0,0,"unknown","logger=unsupported_game_version");
            CloseHandle(file);
        }
        return 0;
    }
    uintptr_t address=(uintptr_t)GetModuleHandleW(NULL)+0x3d6f4d8;
    ULONGLONG start=GetTickCount64(),last=0,begin=start;
    int prevWave=0,prevArena=0;
    char previous[800]="";
    volatile LONG64 *view=counter_view();
    unsigned rows=0;
    for(;;Sleep(100)){
        ULONGLONG now=GetTickCount64();
        Flags f;
        uintptr_t manager=pointer(address);
        char state[800];
        int arena=0,wave=0;
        int ready=manager && block(manager,11100,f.persistent) && block(manager,11102,f.scene) && pointer(address)==manager;
        publish(view,ready?counter(&f):0);
        if(file==INVALID_HANDLE_VALUE)continue;
        if(ready)describe(&f,state,sizeof state,&arena,&wave);
        else strcpy(state,"logger=waiting_for_event_flags");
        if(wave!=prevWave || arena!=prevArena) begin=now;
        prevWave=wave;prevArena=arena;
        if(!strcmp(previous,state) && now-last<10000)continue;
        const char *mode=GetModuleHandleW(L"TitleBridge.dll")?"hardcore":"coop";
        if(!append(file,now-start,wave?now-begin:0,mode,state)){
            CloseHandle(file);file=INVALID_HANDLE_VALUE;continue;
        }
        strcpy(previous,state);
        last=now;
        rows++;
        if(rows==16000){
            append(file,now-start,0,mode,"logger=session_limit");
            CloseHandle(file);file=INVALID_HANDLE_VALUE;
        }
    }
}
BOOL WINAPI DllMain(HINSTANCE self,DWORD reason,LPVOID reserved){
    if(reason==DLL_PROCESS_ATTACH){
        DisableThreadLibraryCalls(self);
        HANDLE thread=CreateThread(NULL,0,monitor,NULL,0,NULL);
        if(thread)CloseHandle(thread);
    }
    return TRUE;
}
#else
static void set(BYTE *p,int n){p[n/8]|=128>>(n%8);}
int main(void){
    Flags sample={0};
    set(sample.persistent,417);
    for(int n=0;n<=13;n++){
        if(n)set(sample.scene,770+n-1);
        for(int dead=0;dead<=n;dead++){
            if(dead)set(sample.scene,783+dead-1);
            if(counter(&sample)!=((n<<8)|(n-dead)))return 11;
        }
        memset(sample.scene,0,sizeof sample.scene);
        for(int i=0;i<n;i++)set(sample.scene,770+i);
    }
    set(sample.persistent,550);
    if(counter(&sample))return 12;
    volatile LONG64 *view=counter_view();
    if(!view)return 13;
    publish(view,0x0d07);
    if((DWORD)*view!=0x47420d07u)return 14;
    WCHAR channel[80];
    swprintf_s(channel,80,L"Local\\GreatBattle.Counter.1.%lu",GetCurrentProcessId());
    HANDLE reader=OpenFileMappingW(FILE_MAP_READ,FALSE,channel);
    if(!reader)return 15;
    CloseHandle(reader);
    UnmapViewOfFile((void*)view);
    CloseHandle(counter_mapping);
    puts("PASS counter: all 105 states, retreat and shared snapshot");
    uintptr_t manager[12]={0},head[8]={0},a[8]={0},b[8]={0};
    Flags flags={0},data={0};
    uint32_t info[]={1000,125,1};
    memcpy((BYTE*)manager+0x1c,info,sizeof info);
    manager[5]=(uintptr_t)data.persistent;manager[7]=(uintptr_t)head;
    head[1]=(uintptr_t)a;a[2]=(uintptr_t)b;a[4]=11100;a[5]=1;
    b[4]=11102;b[5]=2;b[6]=(uintptr_t)data.scene;
    set(data.persistent,610);set(data.persistent,619);set(data.persistent,628);set(data.persistent,637);
    int markers[]={630,631,633,640,690,735,900,340,200,540,541,552,564};
    for(int j=0;j<13;j++)set(data.scene,markers[j]);
    set(data.scene,883);set(data.scene,884);set(data.scene,885);
    if(!block((uintptr_t)manager,11100,flags.persistent)||!block((uintptr_t)manager,11102,flags.scene))return 1;
    char state[800];int t,w;
    describe(&flags,state,sizeof state,&t,&w);
    if(!strstr(state,"arrivalRequest=1 arrivalReplies=3"))return 16;
    if(!strstr(state,"run=0123 role=host arena=1 wave=1 stage=ai_sent") ||
       !strstr(state,"spawned=003 loaded=001 combat=001"))return 2;
    HANDLE file=new_log();
    if(file==INVALID_HANDLE_VALUE)return 3;
    if(!append(file,100,0,"coop",state))return 4;
    flags.scene[630/8]&=~(128>>(630%8));
    set(flags.scene,636);set(flags.persistent,597);
    describe(&flags,state,sizeof state,&t,&w);
    if(!strstr(state,"path=court"))return 8;
    if(!strstr(state,"role=guest")||!strstr(state,"stage=return")||!strstr(state,"awardSent=1"))return 5;
    if(!append(file,300,200,"coop",state))return 6;
    CloseHandle(file);
    flags.scene[80]=64;set(flags.persistent,646);
    describe(&flags,state,sizeof state,&t,&w);
    if(!strstr(state,"path=ash"))return 9;
    if(block((uintptr_t)manager,123,flags.persistent))return 7;
    puts("PASS cooperative trace: indexed/external blocks, host/guest, partial load, award and return");
    return 0;
}
#endif
