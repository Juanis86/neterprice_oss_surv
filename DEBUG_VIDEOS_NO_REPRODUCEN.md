# DEBUG: Los Videos No Se Reproducen en Unity

**Fecha:** 2025-10-19
**Problema:** Los frames HTTP se están descargando del compositor (verified en logs), pero NO se visualizan en Unity

## Estado Confirmado

### ✅ Backend Funcionando
```bash
# Compositor sirviendo frames exitosamente:
2025-10-19 11:52:29 - GET /frame/cam_01 HTTP/1.1" 200 241KB - UnityPlayer/2022.3.10f1
2025-10-19 11:52:29 - GET /frame/cam_02 HTTP/1.1" 200 192KB - UnityPlayer/2022.3.10f1
2025-10-19 11:52:29 - GET /frame/cam_03 HTTP/1.1" 200 205KB - UnityPlayer/2022.3.10f1
2025-10-19 11:52:29 - GET /frame/cam_04 HTTP/1.1" 200 199KB - UnityPlayer/2022.3.10f1
```

**Conclusión:** Unity SÍ está haciendo requests HTTP y recibiendo frames. El problema está en la VISUALIZACIÓN en Unity.

### ❌ Unity NO Mostrando Frames

**Síntoma:** Pantalla negra en los tiles de video a pesar de recibir datos.

**Posibles Causas:**
1. RawImage sin Material asignado
2. Textura no asignándose correctamente
3. Canvas rendering issue
4. Z-order / layer issue
5. Color/Alpha del RawImage
6. GameObject inactivo o deshabilitado

## Pasos de Diagnóstico

### 1. Usar Script de Test Incluido

He creado `TestVideoDisplay.cs` para diagnosticar el problema.

**Instrucciones:**

1. **Abrir Unity Editor**
   ```bash
   cd ui/unity_dashboard
   # Abrir en Unity 2022.3.10f1
   ```

2. **Crear GameObject de Test:**
   - Hierarchy → Click derecho → UI → Raw Image
   - Nombrar: "VideoTest"
   - Asegurarse que esté bajo un Canvas

3. **Adjuntar Script:**
   - Seleccionar "VideoTest"
   - Inspector → Add Component → TestVideoDisplay
   - Verificar que `compositorUrl` = `http://localhost:8081/frame/cam_01`

4. **Verificar RawImage:**
   - Color: White (255, 255, 255, 255)
   - Texture: None (se asignará dinámicamente)
   - Material: None (o Default UI Material)

5. **Presionar Play**

6. **Ver Console:**
   ```
   Esperado:
   🎬 TestVideoDisplay: Iniciando prueba de video desde http://localhost:8081/frame/cam_01
   ✅ TestVideoDisplay: Primer frame recibido! Tamaño: 1920x1080
      RawImage rect: (x:0, y:0, width:800, height:600)
      RawImage enabled: True
      RawImage gameObject active: True
      Canvas: Canvas
   ```

**Si ves el primer frame recibido pero NO ves la imagen:**
→ Problema de rendering del Canvas/RawImage

**Si NO ves "primer frame recibido":**
→ Problema en la descarga HTTP (verificar firewall, localhost access)

### 2. Verificar HttpSnapshotReceiver en SituacionScreen

Si TestVideoDisplay funciona pero SituacionScreen no:

**Buscar en Console:**
```bash
# Unity debe imprimir:
📸 HttpSnapshotReceiver: Iniciando polling @ 10 FPS → http://localhost:8081/frame/cam_XX
✅ HttpSnapshotReceiver: Primer frame recibido (1920x1080)
```

**Si NO aparece:**
1. HttpSnapshotReceiver no se está ejecutando
2. SetCompositorUrl() no se está llamando
3. targetImage es null

### 3. Verificar Configuración UIBootstrap

**Archivo:** `Assets/Scripts/Core/UIBootstrap.cs`

**Verificar:**
```csharp
public bool useWebRTCStreaming = false; // DEBE SER FALSE
```

**Si es `true`:**
- Unity intentará usar WebRTC en lugar del compositor
- Cambiar a `false` y reload scene

### 4. Verificar Scene Configuration

**Archivo:** `Assets/Scenes/SentinelDashboard.unity`

**Buscar objeto UIBootstrap:**
```
UIBootstrap:
  offlineMode: 1         ← Debe ser 1 (offline) o 0 con backend running
  useWebRTCStreaming: 0  ← Debe ser 0 (usar compositor)
```

**Si `useWebRTCStreaming: 1`:**
- Click derecho en scene → Edit
- Buscar UIBootstrap GameObject
- Inspector → Set useWebRTCStreaming = false
- Save scene

### 5. Verificar Compositor Accesible

**Desde terminal:**
```bash
# Test manual
curl http://localhost:8081/frame/cam_01 --output /tmp/test_frame.jpg

# Ver imagen
xdg-open /tmp/test_frame.jpg
```

**Esperado:** Debería mostrar una imagen válida del stream de video

**Si falla:**
```bash
# Verificar compositor corriendo
docker ps | grep compositor

# Ver logs
docker logs --tail 50 sentinel-video-compositor

# Restart compositor
cd deploy/compose
docker-compose -f rtsp-dev.yml -f analytics-dev.yml restart video-compositor
```

## Soluciones Comunes

### Solución 1: RawImage Necesita Material

Si el RawImage no tiene material asignado, puede no renderizar.

**Fix:**
1. Seleccionar GameObject con RawImage
2. Inspector → RawImage → Material → Default UI Material

### Solución 2: Canvas Render Mode

El Canvas debe estar en `Screen Space - Overlay` o `Screen Space - Camera`.

**Fix:**
1. Seleccionar Canvas padre
2. Inspector → Canvas → Render Mode → Screen Space - Overlay

### Solución 3: GameObject Inactivo

Si el GameObject o algún padre está inactivo, no renderiza.

**Fix:**
1. Hierarchy → Verificar que VideoTest y todos sus padres tengan checkbox activo (✓)
2. Si alguno está desactivado, activarlo

### Solución 4: Z-Order / Sorting

Si el RawImage está detrás de otros elementos.

**Fix:**
1. Hierarchy → Mover VideoTest al final de la lista (renderiza último = encima)
2. O ajustar Canvas → Sort Order

### Solución 5: Rebuild Unity Assembly

A veces Unity no recompila correctamente.

**Fix:**
```
Unity Editor → Assets → Reimport All
O cerrar Unity y eliminar Library/ folder (Unity regenerará)
```

## Logs de Diagnóstico

### Console Unity

**Buscar:**
```
✅ HttpSnapshotReceiver: Primer frame recibido
✅ TestVideoDisplay: Primer frame recibido
❌ HttpSnapshotReceiver: Error messages
```

**Si NO hay logs:**
- Script no se está ejecutando
- GameObject deshabilitado
- Componente no adjunto correctamente

### Docker Logs

```bash
# Ver requests de Unity
docker logs --tail 100 sentinel-video-compositor | grep Unity

# Esperado: Múltiples requests HTTP 200
2025-10-19 11:52:29 - GET /frame/cam_01 HTTP/1.1" 200 241KB - UnityPlayer
```

## Siguiente Paso Después del Test

Una vez que `TestVideoDisplay` funcione:

1. **Comparar con HttpSnapshotReceiver:**
   - ¿Qué hace diferente TestVideoDisplay que funciona?
   - ¿RawImage configurado igual?
   - ¿Jerarquía de GameObjects igual?

2. **Aplicar Fix a SituacionScreen:**
   - Asegurarse VideoTileController usa misma configuración
   - Verificar que targetImage se asigna correctamente
   - Verificar que SetCompositorUrl() se llama

3. **Rebuild Scene:**
   - Si todo está bien en código pero no en scene, rebuild scene desde código

## Archivos Relevantes

### Scripts Creados
- `Assets/Scripts/TestVideoDisplay.cs` - Script de diagnóstico simple
- `Assets/Scripts/Components/HttpSnapshotReceiver.cs` - Component de producción
- `Assets/Scripts/Components/VideoTileController.cs` - Controller de tiles

### Archivos a Revisar
- `Assets/Scripts/Screens/SituacionScreen.cs:247` - Llamada a SetCompositorUrl()
- `Assets/Scripts/Core/UIBootstrap.cs:44` - Config useWebRTCStreaming
- `Assets/Scenes/SentinelDashboard.unity` - Scene serialization

## Comandos Útiles

```bash
# Ver logs compositor en tiempo real
docker logs -f sentinel-video-compositor | grep -E "(Unity|GET /frame|✅|❌)"

# Test manual frame download
curl http://localhost:8081/frame/cam_01 --output test.jpg && xdg-open test.jpg

# Verificar todos los servicios
cd deploy/compose
docker-compose -f rtsp-dev.yml -f analytics-dev.yml ps

# Restart solo compositor
docker-compose -f rtsp-dev.yml -f analytics-dev.yml restart video-compositor
```

## Contacto/Escalación

Si después de todos estos pasos NO funciona:

1. **Capturar Screenshots:**
   - Unity Hierarchy mostrando VideoTest y sus padres
   - Unity Inspector de VideoTest mostrando RawImage component
   - Unity Console mostrando logs

2. **Capturar Logs:**
   ```bash
   docker logs sentinel-video-compositor > compositor.log
   ```

3. **Verificar Versión Unity:**
   ```
   Unity Editor → Help → About Unity
   Esperado: 2022.3.10f1
   ```

---

**Próximo Paso:** Ejecutar TestVideoDisplay en Unity y reportar resultados en console.
