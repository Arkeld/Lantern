#include <stdint.h>
#include <stddef.h>
#ifndef _WIN32
int32_t lantern_start(void){return 0;}
uint64_t lantern_event(uint8_t *buf,size_t len,uint64_t *flags){return 0;}
void lantern_put(uint64_t slot,const uint8_t *s,size_t len){}
void lantern_reset(void){}
void lantern_progress(uint64_t total){}
#else
#include "desktop_win.h"
#endif
