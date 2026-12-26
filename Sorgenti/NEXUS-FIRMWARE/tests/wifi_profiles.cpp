#include "../firmware/common/wifi_profiles.hpp"
#include <cassert>
#include <cstdio>
int main(){
  WifiProfiles p;Credentials a{"rete1","pass1"},b{"rete2","pass2"},c{"rete1","passnew"};
  assert(p.valid());p.remember(a);p.remember(b);assert(p.count==2&&!strcmp(p.entries[1].ssid,"rete1"));
  p.remember(c);assert(p.count==2&&!strcmp(p.entries[0].pass,"passnew"));
  for(int i=0;i<15;++i){Credentials x{};snprintf(x.ssid,sizeof(x.ssid),"rete%d",i+10);p.remember(x);}
  assert(p.valid()&&p.count==10&&!strcmp(p.entries[0].ssid,"rete24"));
  assert(!strcmp(p.entries[9].ssid,"rete15"));
  uint8_t wire[352]{};
  size_t size=p.encodeSsidList(wire,sizeof(wire),"rete24");
  assert(size>2&&wire[0]==10&&wire[1]==0);
  unsigned offset=2;
  for(int j=0;j<10;j++){
    size_t n=wire[offset++];
    assert(n>0&&n<=32);
    assert(n==strlen(p.entries[j].ssid));
    assert(memcmp(wire+offset,p.entries[j].ssid,n)==0);
    offset+=n;
  }
  assert(size==offset);
  // The key point: no password bytes ever appear in the read-only serialized list.
  for(unsigned k=0;k<size;k++)assert(wire[k]!='#');
  Credentials withSecret{};
  strcpy(withSecret.ssid,"only-ssid");strcpy(withSecret.pass,"#password-must-not-leak#");
  WifiProfiles privacy{};privacy.remember(withSecret);
  size_t privacySize=privacy.encodeSsidList(wire,sizeof(wire),"only-ssid");
  assert(privacySize==2+1+strlen("only-ssid")&&wire[1]==0);
  for(size_t k=0;k+strlen(withSecret.pass)<=privacySize;k++)
    assert(memcmp(wire+k,withSecret.pass,strlen(withSecret.pass))!=0);
  assert(privacy.encodeSsidList(wire,3,"only-ssid")==0); // Reject undersized output buffer.
  p.count=11;assert(!p.valid());
  assert(p.encodeSsidList(wire,sizeof(wire),nullptr)==0);
  puts("OK: migration, update, capacity, active SSID and no password leakage.");
}
