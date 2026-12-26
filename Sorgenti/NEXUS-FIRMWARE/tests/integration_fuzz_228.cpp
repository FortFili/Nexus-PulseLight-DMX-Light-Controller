// 200 seeded software scenarios of the actual unchanged ESP OutputBank safety.
// This does not claim that Windows/WiFi/hardware has been tested.
#include "../firmware/common/safety.hpp"
#include <cassert>
#include <cstdint>
#include <cstdio>

static uint32_t mix(uint32_t &seed){
  seed ^= seed<<13;seed ^= seed>>17;seed ^= seed<<5;return seed;
}
int main(){
  unsigned scenarios=0;uint64_t transitions=0;
  for(uint32_t seed=1;seed<=200;seed++){
    uint32_t random=seed*0x9e3779b9u;
    OutputBank bank;
    bank.cfg.gap=(seed%4==0?100:seed%4==1?200:seed%4==2?340:500);
    bank.allowed=0xbf; bank.armed=true;
    uint32_t t=5000;uint8_t last=0;
    uint32_t lastOff[8]={};
    for(int k=0;k<200;k++){
      uint32_t u=mix(random);
      t+=5+(u%165);
      bank.target=uint8_t(mix(random)&63);
      uint8_t held=uint8_t(mix(random)&63);
      if(k%3==0)held=0;
      uint8_t released=bank.held & uint8_t(~held);
      bank.held=held;
      bank.releaseMask|=released;
      bank.tick(t);
      assert((bank.mask&0x40)==0);     // CH7 may ONLY be requested by fog operations.
      assert((bank.mask&0x80)==0);     // CH8 is excluded from all test effect masks.
      for(unsigned bit=0;bit<6;bit++){
        uint8_t flag=1u<<bit;
        if((bank.mask&flag)&&!(last&flag)){
          // Held keys use the fixed 100ms cooldown, staged effects use cfg.gap.
          uint32_t required=(held&flag)?100:bank.cfg.gap;
          assert(elapsed(t,lastOff[bit])>=required);
          transitions++;
        }
        if(!(bank.mask&flag)&&(last&flag))lastOff[bit]=t;
      }
      last=bank.mask;
    }
    bank.off(t+1);
    assert(!bank.armed&&bank.mask==0&&bank.held==0);
    assert(bank.remaining(t+2)==0);
    scenarios++;
  }
  printf("PASS %u deterministic ESP protection scenarios, %llu ON transitions, CH7/CH8 isolated\n",scenarios,(unsigned long long)transitions);
}
