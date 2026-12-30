#include "UxPlay-1.73.7/lumacast_approval.h"
int main() {
    return lumacast_approve(u8"iPhone\n Тест", "iPhone") ? 0 : 1;
}
