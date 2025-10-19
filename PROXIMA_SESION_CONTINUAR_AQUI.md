# 🔷 PRÓXIMA SESIÓN - CONTINUAR AQUÍ

## 🎯 ESTADO ACTUAL (2025-10-19)

### ✅ COMPLETADO AL 100%
1. **NEXUS Gateway Rust con JWT** - FUNCIONANDO (puerto 8767)
2. **Cargo workspace** - 6 crates compilando
3. **Documentación completa** - 7 documentos MD
4. **Arquitectura escalable** - 4 topologías definidas
5. **NexusWebSocketClient.cs** - CREADO (280 líneas) pero NO integrado

### ❌ PENDIENTE
1. **Unity UI** - Sigue mostrando "Sentinel"  
2. **Videos** - No se ven (compositor devuelve 404)
3. **Integración** - NexusWebSocketClient NO conectado en UIBootstrap

---

## 📋 TAREAS PARA PRÓXIMA SESIÓN (ORDEN)

### PASO 1: Modificar UIBootstrap.cs
**Archivo**: `ui/unity_dashboard/Assets/Scripts/Core/UIBootstrap.cs`

**Cambios**:
```csharp
// LÍNEA 4: Cambiar namespace
using Sentinel.UI.Services;  →  using Nexus.Core;

// LÍNEA 7: Cambiar namespace
namespace Sentinel.UI.Core  →  namespace Nexus.Core

// LÍNEA 10-29: Actualizar documentación
/// Bootstrap principal del dashboard Sentinel  
→
/// Bootstrap principal del Sistema Operativo NEXUS

// LÍNEA 38: Cambiar URL WebSocket
public string natsWsUrl = "ws://localhost:8765/ws";
→
public string nexusGatewayHttp = "http://localhost:8767";
public string nexusGatewayWs = "ws://localhost:8765";

// LÍNEA 35: Cambiar default offline mode
public bool offlineMode = true;  
→
public bool offlineMode = false;  // Conectar al gateway NEXUS por defecto
```

**Integración de NexusWebSocketClient**:
Buscar donde se inicializa `NatsWsClient` y reemplazar con:
```csharp
private NexusWebSocketClient nexusClient;

void Start() {
    // Inicializar NEXUS client
    GameObject clientObj = new GameObject("NexusWebSocketClient");
    nexusClient = clientObj.AddComponent<NexusWebSocketClient>();
    nexusClient.httpGatewayUrl = nexusGatewayHttp;
    nexusClient.wsGatewayUrl = nexusGatewayWs;
    nexusClient.username = "admin";
    nexusClient.password = "nexus2025";
    
    // Suscribirse a eventos
    nexusClient.OnConnected += OnNexusConnected;
    nexusClient.OnMessageReceived += OnNexusMessage;
    nexusClient.OnError += OnNexusError;
}
```

---

### PASO 2: Crear NexusSplashScreen.cs
**Archivo**: `ui/unity_dashboard/Assets/Scripts/Core/NexusSplashScreen.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;

namespace Nexus.Core
{
    public class NexusSplashScreen : MonoBehaviour
    {
        public Image logoImage;
        public float displayDuration = 3f;
        
        void Start()
        {
            // Cargar logo NEXUS
            Texture2D logoTexture = Resources.Load<Texture2D>("Images/NEXUS/nexus_branding");
            if (logoTexture != null)
            {
                logoImage.sprite = Sprite.Create(
                    logoTexture,
                    new Rect(0, 0, logoTexture.width, logoTexture.height),
                    new Vector2(0.5f, 0.5f)
                );
            }
            
            Invoke("HideSplash", displayDuration);
        }
        
        void HideSplash()
        {
            gameObject.SetActive(false);
        }
    }
}
```

---

### PASO 3: Actualizar Textos Sentinel → NEXUS

**Archivos a modificar**:
```bash
# Buscar todos los archivos con "Sentinel"
grep -r "Sentinel" ui/unity_dashboard/Assets/Scripts/ --include="*.cs" -l

# Para cada archivo, reemplazar:
# "Sentinel" → "NEXUS"
# "sentinel" → "nexus"  
# namespace Sentinel.* → namespace Nexus.*
```

**Comando automático**:
```bash
cd ui/unity_dashboard/Assets/Scripts
find . -name "*.cs" -exec sed -i 's/namespace Sentinel/namespace Nexus/g' {} \;
find . -name "*.cs" -exec sed -i 's/Sentinel Dashboard/NEXUS Control Center/g' {} \;
find . -name "*.cs" -exec sed -i 's/Sentinel UI/NEXUS UI/g' {} \;
```

---

### PASO 4: Arreglar Video Compositor

**Problema**: Video compositor devuelve 404 en `/grid/2x2`

**Diagnóstico**:
```bash
# Ver logs
docker logs sentinel-video-compositor | tail -50

# Ver errores H.264
docker logs sentinel-video-compositor 2>&1 | grep "error"
```

**Soluciones posibles**:
1. Reiniciar compositor: `docker restart sentinel-video-compositor`
2. Verificar streams RTSP: `docker logs sentinel-mediamtx`
3. Revisar código compositor: `core/video_compositor/compositor.py`

---

### PASO 5: Compilar Unity

**Opción A: Build Linux**:
```bash
cd ui/unity_dashboard
./build_linux.sh
```

**Opción B: Build desde Unity Editor**:
```bash
# Abrir Unity Editor
unity-editor ui/unity_dashboard

# File → Build Settings
# Platform: Linux
# Build
```

---

### PASO 6: Probar Sistema Completo

```bash
# Terminal 1: NEXUS Gateway
cargo run --bin nexus-gateway -- -p 8767

# Terminal 2: Unity
cd ui/unity_dashboard
./app.x86_64
```

**Verificar**:
- [ ] Unity muestra "NEXUS" en lugar de "Sentinel"
- [ ] Login automático con JWT funciona
- [ ] Videos se ven en las cámaras
- [ ] Logos NEXUS visibles

---

## 🔧 COMANDOS ÚTILES

### Ver estado NEXUS Gateway
```bash
curl http://localhost:8767/health
```

### Probar JWT login
```bash
curl -X POST http://localhost:8767/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"nexus2025"}'
```

### Ver servicios Docker
```bash
docker ps --format "table {{.Names}}\t{{.Status}}"
```

### Ver logs Unity
```bash
tail -f ui/unity_dashboard/Logs/Player.log
```

---

## 📁 ARCHIVOS CLAVE

**Ya creados (listos para usar)**:
- `ui/unity_dashboard/Assets/Scripts/Core/NexusWebSocketClient.cs` ✅
- `ui/unity_dashboard/Assets/Images/NEXUS/nexus_branding.png` ✅
- `ui/unity_dashboard/Assets/Images/NEXUS/nexus_branding2.png` ✅
- `crates/nexus-gateway/src/main.rs` ✅ (Gateway funcional)
- `crates/nexus-gateway/src/jwt.rs` ✅ (JWT funcional)

**Por modificar**:
- `ui/unity_dashboard/Assets/Scripts/Core/UIBootstrap.cs` ❌
- Todos los scripts con namespace `Sentinel.*` ❌

**Por crear**:
- `ui/unity_dashboard/Assets/Scripts/Core/NexusSplashScreen.cs` ❌

---

## 🎯 OBJETIVO FINAL

**Cuando termines, el usuario debe ver**:
1. **Splash screen** con logo NEXUS al inicio
2. **Texto "NEXUS Corp"** en lugar de "Sentinel"
3. **Login automático** con JWT (admin/nexus2025)
4. **Videos funcionando** en las 16 cámaras
5. **Colores azul NEXUS** en la UI

---

## ⚠️ PROBLEMAS CONOCIDOS

1. **Video compositor devuelve 404** - Necesita reinicio o debugging
2. **30+ procesos background** corriendo - Hacer cleanup
3. **Git push colgado** - Kill proceso si es necesario

---

## 📊 MÉTRICAS ACTUALES

- Archivos creados: 28
- Líneas código: ~3,400
- Tests pasando: 3/3 (100%)
- JWT funcionando: ✅
- Unity actualizada: ❌ (próxima sesión)

---

🔷 **NEXUS Corp v1.0.0-alpha**

**Backend**: ✅ Listo y funcionando  
**Frontend**: ❌ Pendiente integración

**"Próxima sesión: Hacer visible lo que ya construimos"**
