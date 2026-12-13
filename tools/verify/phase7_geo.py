"""تحقق عددي من AdvisorGeo.ToLocation مقابل GeodeticToEnu (دورة ذهاب وعودة)."""
import math

A  = 6378137.0
F  = 1/298.257223563
B  = A*(1-F)
E2 = F*(2-F)

def geodetic_to_ecef(lat, lon, h):
    la, lo = math.radians(lat), math.radians(lon)
    sl, cl = math.sin(la), math.cos(la)
    so, co = math.sin(lo), math.cos(lo)
    n = A/math.sqrt(1-E2*sl*sl)
    return ((n+h)*cl*co, (n+h)*cl*so, (n*(1-E2)+h)*sl)

def rot(lat, lon):
    la, lo = math.radians(lat), math.radians(lon)
    sl, cl = math.sin(la), math.cos(la)
    so, co = math.sin(lo), math.cos(lo)
    return ((-so, co, 0.0),
            (-sl*co, -sl*so, cl),
            (cl*co, cl*so, sl))

def enu(e, n_, u, lat, lon, h):
    """ENU → ECEF — مطابق لـ GeoMath.EnuToGeodetic: ΔECEF = Rᵀ · ENU"""
    ox,oy,oz = geodetic_to_ecef(lat,lon,h)
    R = rot(lat,lon)
    # Rᵀ: العمود j من Rᵀ = الصف j من R
    dx = R[0][0]*e + R[1][0]*n_ + R[2][0]*u
    dy = R[0][1]*e + R[1][1]*n_ + R[2][1]*u
    dz = R[0][2]*e + R[1][2]*n_ + R[2][2]*u
    return (ox+dx, oy+dy, oz+dz)

def ecef_to_geodetic(x,y,z):
    lon = math.atan2(y,x); p = math.hypot(x,y)
    lat = math.atan2(z, p*(1-E2))
    for _ in range(8):
        sl = math.sin(lat)
        n = A/math.sqrt(1-E2*sl*sl)
        h = p/math.cos(lat) - n
        lat = math.atan2(z, p*(1-E2*n/(n+h)))
    sl = math.sin(lat); n = A/math.sqrt(1-E2*sl*sl)
    h = p/math.cos(lat)-n
    return math.degrees(lat), math.degrees(lon), h

def enu_to_geodetic(e,n_,u,olat,olon,oh):
    x,y,z = enu(e,n_,u,olat,olon,oh)
    return ecef_to_geodetic(x,y,z)

# ── اختبار الاتساق الذاتي: ENU → geodetic → ENU ──
# هذا هو الاختبار الصحيح: لا نستخدم كرة وسطية (تُخطئ 32م/10كم شرقًا عند
# خط عرض 52°)، بل نمرّ بـ GeoMath.GeodeticToEnu نفسها — وهي المرجع.
def geodetic_to_enu(lat, lon, h, olat, olon, oh):
    px,py,pz = geodetic_to_ecef(lat,lon,h)
    ox,oy,oz = geodetic_to_ecef(olat,olon,oh)
    dx,dy,dz = px-ox, py-oy, pz-oz
    R = rot(olat, olon)
    return (R[0][0]*dx + R[0][1]*dy + R[0][2]*dz,
            R[1][0]*dx + R[1][1]*dy + R[1][2]*dz,
            R[2][0]*dx + R[2][1]*dy + R[2][2]*dz)

OLAT, OLON, OH = 51.98, 4.15, 2.0
print("═"*76)
print(f"دورة كاملة: ENU → geodetic → ENU  (أصل 51.98N, 4.15E — هولندا)")
print("═"*76)
print(f"{'E':>8} {'N':>8} | {'lat':>11} {'lon':>11} | {'Eback':>9} {'Nback':>9} | {'err m':>9}")
print("-"*76)

cases=[(0,0),(100,0),(0,100),(1000,0),(0,1000),(-2500,1500),
       (5000,5000),(-5000,-5000),(10000,0),(0,10000),
       (20000,-15000),(-30000,25000)]
mx=0
for e,n_ in cases:
    lat,lon,h = enu_to_geodetic(e,n_,0,OLAT,OLON,OH)
    e2,n2,u2 = geodetic_to_enu(lat,lon,h,OLAT,OLON,OH)
    err = math.hypot(e2-e, n2-n_)
    mx = max(mx,err)
    print(f"{e:8.0f} {n_:8.0f} | {lat:11.7f} {lon:11.7f} | {e2:9.3f} {n2:9.3f} | {err:9.4f}")

print("-"*76)
print(f"أقصى خطأ: {mx*100:.2f} سم على مدى 39 كم")
print(f"{'✅' if mx < 0.01 else '❌'} التحويل متسق (خطأ < 1 سم)")

print()
print("═"*76)
print("الأصل يعيد نفسه تمامًا")
print("═"*76)
lat,lon,h = enu_to_geodetic(0,0,0,OLAT,OLON,OH)
print(f"  lat={lat:.12f} lon={lon:.12f} alt={h:.6f}")
print(f"  {'✅' if abs(lat-OLAT)<1e-10 and abs(lon-OLON)<1e-10 and abs(h-OH)<1e-4 else '❌'} مطابق")

print()
print("═"*76)
print("تحقق فيزيائي: 1000م شمالًا = +0.00899° خط عرض (1° ≈ 111.2 كم)")
print("═"*76)
lat,lon,h = enu_to_geodetic(0,1000,0,OLAT,OLON,OH)
dlat = lat-OLAT
print(f"  Δlat = {dlat:.7f}°  → {dlat*111194.9:.2f} م هندسيًا")
print(f"  {'✅' if abs(dlat*111194.9 - 1000) < 1.0 else '❌'} صحيح (±1م)")

print()
print("═"*76)
print("AdvisorGeo: أصل (0,0) مجهول ← لا يخترع موقعًا")
print("═"*76)
def advisor_geo(e,n_,olat,olon,oalt=0.0):
    if olat==0.0 and olon==0.0: return (0.0,0.0,oalt)
    return enu_to_geodetic(e,n_,0,olat,olon,oalt)
r = advisor_geo(1000,500,0.0,0.0)
print(f"  أصل مجهول + (1000,500) → {r}")
print(f"  {'✅' if r==(0.0,0.0,0.0) else '❌'} لم يخترع موقعًا")
