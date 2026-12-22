// Loaded by me3 only in the two offline hardcore profiles.
// Menu request layout for ER 2.7.2.0: veeenu/eldenring-practice-tool,
// lib/libeldenring/src/{pointers.rs,codegen/base_addresses.rs}.
// GameMan fields: vswarte/eldenring-rs crates/eldenring/src/cs/game_man.rs.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdio.h>

typedef struct {
    volatile LONG request, tick, active, slot, world, saving, ack, menu, data, pending;
} TitleState;

static int read_local(uintptr_t at, void *value, SIZE_T n) {
    SIZE_T copied=0;
    return at>=65536 && ReadProcessMemory(GetCurrentProcess(),(void*)at,value,n,&copied) && copied==n;
}
static uintptr_t ptr(uintptr_t at) {
    uintptr_t result=0;
    return read_local(at,&result,sizeof result) ? result : 0;
}
static DWORD WINAPI run(void *unused) {
    char name[80];
    snprintf(name,sizeof name,"Local\\GreatBattle.Title.24.%lu",GetCurrentProcessId());
    uintptr_t base=(uintptr_t)GetModuleHandleW(NULL);
    HANDLE map=NULL;
    for(int i=0;i<600 && !map;i++) {
        Sleep(100);
        map=OpenFileMappingA(FILE_MAP_WRITE,FALSE,name);
    }
    if(!map)return 0;
    TitleState *s=(TitleState*)MapViewOfFile(map,FILE_MAP_WRITE,0,0,sizeof(TitleState));
    CloseHandle(map);
    if(!s)return 0;
    for(;;Sleep(50)) {
        uintptr_t world=0, gm=0, menu=0, data=0;
        if(!read_local(base+0x3d6d018,&world,8) || !read_local(base+0x3d709a8,&gm,8) ||
           !read_local(base+0x3d72840,&menu,8) || !read_local(base+0x3d64fb8,&data,8))continue;
        uintptr_t ctrl=menu?ptr(menu+8):0;
        uintptr_t player=world?ptr(world+0x1e508):0;
        LONG slot=-1, saving=-1;
        BYTE pending=0xff, quit=0xff;
        if(gm) {
            read_local(gm+0xac0,&slot,4);
            read_local(gm+0xb80,&saving,4);
            read_local(gm+0xb72,&pending,1);
        }
        if(ctrl)read_local(ctrl+0x5d,&quit,1);
        LONG active=player && slot>=0 && slot<10;
        InterlockedIncrement(&s->tick);
        s->slot=slot; s->world=world!=0; s->active=active; s->saving=saving;
        s->menu=ctrl!=0; s->data=data && ptr(data+8); s->pending=pending;
        LONG request=InterlockedExchange(&s->request,0);
        if(request>0 && request<=10 && active && slot==request-1 && !pending && !quit
            && ptr(base+0x3d72840)==menu && ptr(menu+8)==ctrl && ptr(base+0x3d6d018)==world) {
            // Ask the game to perform its normal quit-to-title save and teardown.
            if(__atomic_compare_exchange_n((BYTE*)(ctrl+0x5d),&quit,1,0,__ATOMIC_SEQ_CST,__ATOMIC_RELAXED))
                InterlockedIncrement(&s->ack);
        }
        InterlockedIncrement(&s->tick);
    }
}
BOOL WINAPI DllMain(HINSTANCE self,DWORD reason,LPVOID reserved) {
    if(reason==DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(self);
        HANDLE worker=CreateThread(NULL,0,run,NULL,0,NULL);
        if(worker)CloseHandle(worker);
    }
    return TRUE;
}