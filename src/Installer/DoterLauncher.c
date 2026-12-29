#define WIN32_LEAN_AND_MEAN
#include <windows.h>
int WINAPI wWinMain(HINSTANCE inst,HINSTANCE prev,LPWSTR ignored,int show){
 HANDLE signal=OpenEventW(EVENT_MODIFY_STATE,FALSE,L"Local\\DoterPortableV1Toggle");
 if(signal){BOOL ok=SetEvent(signal);CloseHandle(signal);if(ok)return 0;}
 wchar_t path[32768];DWORD n=GetModuleFileNameW(NULL,path,32768);
 if(!n||n>=32768)return 1;
 while(n&&path[n-1]!=L'\\')n--;
 const wchar_t suffix[]=L"Native\\DoterNative.exe";
 if(n+sizeof(suffix)/sizeof(wchar_t)>=32768)return 2;
 for(DWORD j=0;j<sizeof(suffix)/sizeof(wchar_t);j++)path[n+j]=suffix[j];
 STARTUPINFOW si={0};PROCESS_INFORMATION pi={0};si.cb=sizeof(si);
 BOOL launched=CreateProcessW(path,NULL,NULL,NULL,FALSE,CREATE_NO_WINDOW,NULL,NULL,&si,&pi);
 if(launched){CloseHandle(pi.hThread);CloseHandle(pi.hProcess);return 0;}
 MessageBoxW(NULL,L"Could not start Doter. Repair the installation using DoterSetup.",L"Doter",MB_ICONERROR|MB_OK);
 return 3;
}
