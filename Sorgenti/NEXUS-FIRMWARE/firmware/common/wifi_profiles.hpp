#pragma once
#include <stdint.h>
#include <string.h>
struct Credentials { char ssid[33], pass[65]; };
struct WifiProfiles {
  static constexpr uint8_t capacity=10;
  uint8_t count=0;
  Credentials entries[capacity]={};
  bool valid() const {
    if(count>capacity)return false;
    for(uint8_t i=0;i<count;++i)
      if(!entries[i].ssid[0] || !memchr(entries[i].ssid,0,sizeof(entries[i].ssid)) ||
         !memchr(entries[i].pass,0,sizeof(entries[i].pass)))return false;
    return true;
  }
  // Read-only wire format: count, active index (255 if none), then [length, SSID UTF-8 bytes].
  // The password field is NEVER transmitted. Buffer max 352 bytes (10 * 33 + 2).
  size_t encodeSsidList(uint8_t* out,size_t cap,const char* activeSsid) const {
    if(!out || cap<2 || !valid()) return 0;
    out[0]=count; out[1]=255;
    size_t used=2;
    for(uint8_t i=0;i<count;++i){
      const size_t n=strnlen(entries[i].ssid,sizeof(entries[i].ssid));
      if(n==0 || n>32 || used+1+n>cap)return 0;
      if(activeSsid && strcmp(activeSsid,entries[i].ssid)==0)out[1]=i;
      out[used++]=uint8_t(n);
      memcpy(out+used,entries[i].ssid,n);used+=n;
    }
    return used;
  }
  // Newest configured network first; replace credentials for an existing SSID.
  void remember(const Credentials& c) {
    if(!c.ssid[0] || !memchr(c.ssid,0,sizeof(c.ssid)) || !memchr(c.pass,0,sizeof(c.pass)))return;
    uint8_t pos=0;
    while(pos<count && strcmp(entries[pos].ssid,c.ssid)!=0)++pos;
    if(pos==count && count<capacity)++count;
    if(pos>=capacity)pos=capacity-1;
    for(uint8_t i=pos;i>0;--i)entries[i]=entries[i-1];
    entries[0]=c;
  }
};
