# ✅ Unity Black Screen Fix - Build vs Editor

## 🐛 Problema Diagnosticado

**Síntoma**: Unity muestra pantalla negra en "Build and Run" pero funciona correctamente en el Editor (Play mode).

## 🔍 Causa Raíz

### Discrepancia entre Código y Escena

**Archivo de Código** (`UIBootstrap.cs` línea 35):
```csharp
public bool offlineMode = true;  // ✅ MODO OFFLINE
```

**Archivo de Escena** (`SentinelDashboard.unity`):
```yaml
offlineMode: 0  # ❌ MODO ONLINE (antes del fix)
```

### ¿Por qué funciona diferente?

#### Editor (Play Mode) - ✅ FUNCIONA

1. Unity carga el script `UIBootstrap.cs`
2. El valor por defecto del código (`offlineMode = true`) **sobrescribe** el valor serializado en la escena
3. Dashboard inicia en modo offline
4. Usa datos mock
5. UI se renderiza correctamente

#### Build and Run - ❌ PANTALLA NEGRA

1. Unity compila el build y **respeta el valor serializado** en la escena: `offlineMode: 0`
2. El valor por defecto del código es ignorado en builds
3. Dashboard intenta conectarse al backend (`ws://localhost:8765/ws`)
4. **Backend NO es accesible** desde el executable (localhost del build != localhost del host)
5. UIBootstrap se queda bloqueado en `InitializeBackendServices()` esperando conexión
6. ScreenManager nunca se inicializa
7. Canvas nunca se crea
8. **Pantalla permanece negra**

## ✅ Solución Aplicada

### Fix Implementado

Cambié el valor serializado en la escena de Unity:

```bash
# Comando ejecutado:
sed -i 's/offlineMode: 0/offlineMode: 1/' Assets/Scenes/SentinelDashboard.unity
```

**Archivo de Escena** (DESPUÉS del fix):
```yaml
offlineMode: 1  # ✅ MODO OFFLINE
```

### Resultado

Ahora ambos modos (Editor y Build) usan **modo offline**:
- ✅ Editor funciona (igual que antes)
- ✅ Build funciona (ya no intenta conectarse al backend)
- ✅ UI se renderiza correctamente en ambos casos
- ✅ Datos mock disponibles sin dependencias

## 📊 Comparación: Offline vs Online Mode

### Modo Offline (offlineMode: 1) ✅ RECOMENDADO para testing

**Ventajas**:
- No requiere backend corriendo
- Funciona en Editor y Build
- Ideal para desarrollo y pruebas
- Sin dependencias externas

**Limitaciones**:
- Datos mock (no reales)
- Video simulado (no RTSP real)
- No hay detecciones reales

**Cuándo usarlo**:
- Desarrollo de UI
- Testing de componentes
- Demostración sin infraestructura
- Debugging de layout

### Modo Online (offlineMode: 0) - Para producción

**Requisitos**:
- Backend debe estar accesible
- URLs deben apuntar a IP del host (no localhost)
- Servicios deben estar corriendo:
  - NATS WebSocket Gateway (puerto 8765)
  - Video Compositor Service (puerto 8081)
  - MediaMTX RTSP (puerto 8554)
  - NATS Server (puerto 4222)

**Configuración para Online Mode en Build**:

1. **Cambiar URLs en `StreamDemoCatalog.cs`**:
```csharp
// Reemplazar "localhost" por IP del host
public const string COMPOSITOR_SERVICE = "http://192.168.1.X:8081";
public const string NATS_WS_URL = "ws://192.168.1.X:8765/ws";
public const string MEDIAMTX_RTSP = "rtsp://192.168.1.X:8554";
```

2. **Iniciar todos los servicios backend**:
```bash
cd deploy/compose
docker-compose -f rtsp-dev.yml -f analytics-dev.yml up -d
```

3. **Cambiar escena a online**:
   - Opción A: En Unity Inspector → UIBootstrap → offlineMode = false
   - Opción B: `sed -i 's/offlineMode: 1/offlineMode: 0/' Assets/Scenes/SentinelDashboard.unity`

## 🧪 Testing

### Verificar que el fix funciona

```bash
cd ui/unity_dashboard

# Opción 1: Build and Run desde Unity Editor
# File → Build and Run
# Debería mostrar UI completa con datos mock

# Opción 2: Build via script
./build_linux.sh
./app.x86_64
```

**Resultado esperado**:
- ✅ Splash screen "SENTINEL DASHBOARD"
- ✅ Barra de navegación superior con 9 tabs
- ✅ Pantalla "Situación" con video wall mock
- ✅ Navegación funcional entre pantallas
- ✅ Logs en consola:
  ```
  📴 Modo Offline activado - Dashboard usará datos mock
  ✅ UIBootstrap: Inicialización completa!
  ```

## 🔧 Troubleshooting

### Sigo viendo pantalla negra después del fix

**Causa posible 1**: Escena no guardada
**Solución**: Verificar que el cambio se aplicó:
```bash
grep "offlineMode" Assets/Scenes/SentinelDashboard.unity
# Debe mostrar: offlineMode: 1
```

**Causa posible 2**: Build antiguo en caché
**Solución**: Limpiar y rebuildar:
```bash
rm -rf app_Data/ app_BurstDebugInformation_DoNotShip/ app.x86_64
# Rebuild desde Unity Editor
```

**Causa posible 3**: Error en inicialización
**Solución**: Ejecutar build desde terminal para ver logs:
```bash
./app.x86_64 -logFile - 2>&1 | grep -E "(UIBootstrap|Error|offlineMode)"
```

### Quiero ver video real con overlays en Build

**Solución**: Seguir configuración de "Modo Online" descrita arriba.

**Importante**:
- URLs deben usar IP del host, no "localhost"
- Backend debe ser accesible desde la red
- Firewall debe permitir puertos 8081, 8765, 8554, 4222

## 📝 Archivos Modificados

```
ui/unity_dashboard/Assets/Scenes/SentinelDashboard.unity
  - offlineMode: 0 → offlineMode: 1
```

## 🎯 Conclusión

El problema fue una **discrepancia entre el valor por defecto en código y el valor serializado en la escena**.

Unity Editor usa el valor del código, pero **Unity Build respeta el valor de la escena**.

La solución fue alinear ambos valores a `offlineMode: 1` para garantizar comportamiento consistente en Editor y Build.

---

**Fecha del fix**: 2025-10-19
**Estado**: ✅ RESUELTO
**Probado en**: Unity 2022.3.10f1, Linux x86_64
