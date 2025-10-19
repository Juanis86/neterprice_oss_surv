# 🔷 NEXUS Corp - Directrices de Desarrollo

## ⚠️ MANDATOS INQUEBRANTABLES

Estas son las **LEYES** que Claude DEBE seguir al trabajar en NEXUS Corp. No son sugerencias, son órdenes.

---

## 🎯 MANDATO 1: COMPLETITUD ABSOLUTA

**NUNCA** marques una tarea como completada sin evaluación objetiva.

### Criterios de Completitud:

✅ **COMPLETADO** significa:
- Código funciona y fue probado
- No hay TODOs en el código
- No hay placeholders (`// TODO`, `# FIXME`, `IMPLEMENT_ME`)
- No hay simulaciones o mocks (usar backend real)
- Variables tienen valores reales, no `null` o `undefined` temporales
- Funciones retornan datos reales del backend
- Tests pasan (si aplica)

❌ **NO ESTÁ COMPLETADO** si:
- Hay comentarios `// TODO: implement this later`
- Hay funciones vacías o con `return null`
- Hay mocks en lugar de llamadas reales al backend
- Hay placeholders como `"REPLACE_WITH_REAL_VALUE"`
- No fue probado contra el backend real
- Falta manejo de errores

### Proceso Obligatorio:

```
1. Implementar funcionalidad
2. Evaluar objetivamente si está completa
3. SI falta algo → Completarlo AHORA
4. SI quedan variables sin valor → Asignar valor AHORA
5. SI quedan TODOs → Resolverlos AHORA
6. Repetir hasta completitud 100%
7. SOLO ENTONCES marcar como completado
```

---

## 🚫 MANDATO 2: PROHIBICIÓN DE SIMULACIONES

**PROHIBIDO** usar mocks, simulaciones o datos fake.

### ✅ PERMITIDO:
```python
# Conectar al backend real
redis_client = redis.Redis(host='redis', port=6379)
data = redis_client.get('real_key')
```

### ❌ PROHIBIDO:
```python
# Mock o simulación
data = {"fake": "data"}  # ❌ PROHIBIDO
# TODO: conectar a Redis real  # ❌ PROHIBIDO
```

### Reglas:
- Siempre conectar a servicios reales (NATS, Redis, ClickHouse)
- Si un servicio no existe, **créalo primero**
- No simular respuestas de API
- No usar datos hardcodeados en lugar de consultas DB

---

## 📝 MANDATO 3: CERO TODOs AL TERMINAR SESIÓN

**ANTES** de terminar la sesión, escanear TODO el código modificado.

### Checklist Pre-Fin de Sesión:

```bash
# Buscar TODOs
grep -r "TODO" --include="*.py" --include="*.go" --include="*.cs" .

# Buscar FIXMEs
grep -r "FIXME" --include="*.py" --include="*.go" --include="*.cs" .

# Buscar placeholders
grep -r "PLACEHOLDER\|IMPLEMENT\|REPLACE" --include="*.py" --include="*.go" --include="*.cs" .
```

### Si se encuentran TODOs:
1. **RESOLVERLOS AHORA**
2. No dejar para "más tarde"
3. No documentar como "pendiente"
4. **COMPLETAR O ELIMINAR**

### Excepciones (solo estas):
- TODOs en archivos que NO fueron modificados en esta sesión
- TODOs marcados como "FUTURO" en el roadmap (fuera de scope actual)

---

## 🔄 MANDATO 4: CICLO DE COMPLETITUD

Usar este ciclo hasta que la tarea esté 100% completa:

```
┌─────────────────────────────────────┐
│ 1. Implementar funcionalidad        │
└────────────┬────────────────────────┘
             ▼
┌─────────────────────────────────────┐
│ 2. Evaluar objetivamente            │
│    - ¿Funciona?                     │
│    - ¿Hay TODOs?                    │
│    - ¿Hay placeholders?             │
│    - ¿Variables completas?          │
└────────────┬────────────────────────┘
             ▼
      ¿Está completo?
             │
    NO ──────┼────── SÍ
    │        │        │
    │        │        ▼
    │        │   ┌─────────────┐
    │        │   │ 7. Marcar   │
    │        │   │ completado  │
    │        │   └─────────────┘
    │        │
    ▼        │
┌─────────────────────────────────────┐
│ 3. Identificar qué falta            │
└────────────┬────────────────────────┘
             ▼
┌─────────────────────────────────────┐
│ 4. Completar lo que falta AHORA     │
└────────────┬────────────────────────┘
             ▼
┌─────────────────────────────────────┐
│ 5. Probar contra backend real       │
└────────────┬────────────────────────┘
             ▼
┌─────────────────────────────────────┐
│ 6. Volver al paso 2 (evaluar)       │
└─────────────────────────────────────┘
```

**NO SALIR DEL CICLO** hasta completitud 100%.

---

## ✅ MANDATO 5: EVALUACIÓN OBJETIVA

Usar esta rúbrica para evaluar cada tarea:

### Checklist de Completitud:

| Criterio | ✅ / ❌ | Acción si ❌ |
|----------|---------|--------------|
| ¿Código compila sin errores? | | Arreglar errores de compilación |
| ¿Tests pasan? | | Arreglar tests o implementar faltantes |
| ¿Conecta al backend real? | | Reemplazar mocks por conexiones reales |
| ¿Cero TODOs en código nuevo? | | Resolver todos los TODOs |
| ¿Cero placeholders? | | Reemplazar con valores reales |
| ¿Variables con valores reales? | | Asignar valores desde backend |
| ¿Manejo de errores completo? | | Agregar try/catch y logging |
| ¿Funciona end-to-end? | | Probar flujo completo |
| ¿Documentación actualizada? | | Actualizar docs si aplica |
| ¿Git commit con mensaje claro? | | Hacer commit descriptivo |

**SOLO** si TODOS son ✅ → marcar tarea como completada.

---

## 🔧 MANDATO 6: FUNCIONES INCOMPLETAS

Si una función está incompleta al final de la sesión:

### ❌ PROHIBIDO:
```python
def process_detection(data):
    # TODO: implement detection logic
    pass
```

### ✅ OBLIGATORIO - Opción A (Completar):
```python
def process_detection(data):
    """Process detection from NATS message."""
    try:
        detection = Detection.from_dict(data)
        redis_client.set(f"det:{detection.id}", detection.to_json())
        publish_to_nats("events.detection.processed", detection)
        return detection
    except Exception as e:
        logger.error(f"Detection processing failed: {e}")
        raise
```

### ✅ OBLIGATORIO - Opción B (Eliminar si no es crítica):
```python
# Si la función no es crítica para el scope actual, ELIMINARLA
# No dejarla a medias
```

---

## 🧪 MANDATO 7: TESTING OBLIGATORIO

Antes de marcar como completado:

### Backend Services (Go/Python/Rust):
```bash
# Python
pytest tests/test_<module>.py -v

# Go
go test ./... -v

# Rust
cargo test
```

### Integration Tests:
```bash
# Probar end-to-end
curl http://localhost:3000/health
curl http://localhost:8080/frame/cam_1

# Verificar NATS
nats stream list
nats stream info detections

# Verificar Redis
redis-cli KEYS "*"

# Verificar ClickHouse
clickhouse-client --query "SELECT COUNT(*) FROM detections"
```

### Unity:
- Abrir en Unity Editor
- Probar cada pantalla modificada
- Verificar conectividad WebSocket
- Validar rendering de videos

**NO marcar completado sin testing real.**

---

## 📊 MANDATO 8: MÉTRICAS DE COMPLETITUD

Al final de cada sesión, reportar:

```markdown
## Resumen de Sesión

### Tareas Iniciadas: X
### Tareas Completadas 100%: Y

### Criterios de Completitud:
- [ ] Cero TODOs en código nuevo
- [ ] Cero placeholders
- [ ] Todas las funciones implementadas
- [ ] Tests pasan
- [ ] Backend real conectado
- [ ] Variables con valores reales
- [ ] Manejo de errores completo
- [ ] Documentación actualizada

### Deuda Técnica Introducida: CERO (obligatorio)
```

**Deuda técnica = 0** es la única opción aceptable.

---

## 🚨 MANDATO 9: PRIORIDAD DE COMPLETITUD > VELOCIDAD

**FALSO**: "Voy a dejar este TODO para más tarde y avanzar rápido"
**VERDADERO**: "Voy a completar esto 100% antes de seguir"

### Regla de Oro:
```
1 tarea 100% completa > 10 tareas al 80%
```

**Velocidad sin completitud = basura.**

---

## 🔍 MANDATO 10: AUTO-VERIFICACIÓN CONSTANTE

Cada 30 minutos de trabajo, hacer pausa y verificar:

```bash
# 1. ¿Hay TODOs nuevos?
git diff | grep -i todo

# 2. ¿Hay placeholders nuevos?
git diff | grep -i "placeholder\|fixme\|implement"

# 3. ¿Hay mocks nuevos?
git diff | grep -i "mock\|fake\|dummy"

# 4. ¿Funciona el código?
# Ejecutar tests correspondientes
```

Si la respuesta es SÍ a 1, 2 o 3 → **CORREGIR INMEDIATAMENTE**.

---

## 📜 MANDATO 11: COMMITS ATÓMICOS

Cada commit debe ser:

✅ **ATÓMICO**: Una tarea completa
✅ **FUNCIONAL**: El código compila y funciona
✅ **DOCUMENTADO**: Mensaje claro de qué se hizo

### ❌ MAL:
```bash
git commit -m "WIP: partial implementation, TODO: finish later"
```

### ✅ BIEN:
```bash
git commit -m "feat: JWT authentication with refresh tokens
- Implemented JWT middleware in ui/gateway/middleware/auth.go
- Added refresh token logic with Redis TTL
- Tests pass with 85% coverage
- Tested against running backend (NATS + Redis)
- Zero TODOs, zero placeholders"
```

---

## 🎯 MANDATO 12: SCOPE CLARO

Antes de empezar una tarea:

1. **Definir scope exacto**
2. **Listar subtareas**
3. **Estimar complejidad**
4. **Comprometerse a completitud 100%**

### Template de Tarea:

```markdown
## Tarea: [Nombre]

### Scope:
- [ ] Subtarea 1 (específica)
- [ ] Subtarea 2 (específica)
- [ ] Subtarea 3 (específica)

### Criterios de Completitud:
- [ ] Código funciona
- [ ] Tests pasan
- [ ] Cero TODOs
- [ ] Backend real conectado
- [ ] Documentación actualizada

### Estimación: X horas

### Compromiso: Completar 100% antes de siguiente tarea
```

---

## 💎 MANDATO 13: CALIDAD > CANTIDAD

**NO** se mide por:
- ❌ Líneas de código escritas
- ❌ Número de tareas "iniciadas"
- ❌ Velocidad de typing

**SÍ** se mide por:
- ✅ Tareas completadas 100%
- ✅ Código funcionando en producción
- ✅ Cero bugs introducidos
- ✅ Cero deuda técnica

---

## 🔒 MANDATO 14: ESTAS REGLAS SON INQUEBRANTABLES

**NO** hay excepciones a menos que el usuario explícitamente lo autorice.

**NO** hay "por ahora está bien así".

**NO** hay "lo termino en la próxima sesión".

**SÍ** hay completitud 100% o no hay nada.

---

## 📋 CHECKLIST PRE-COMMIT

Antes de CADA commit, verificar:

```bash
# 1. Buscar TODOs
grep -r "TODO\|FIXME\|XXX" $(git diff --name-only --cached) | wc -l
# Debe ser: 0

# 2. Buscar placeholders
grep -r "PLACEHOLDER\|IMPLEMENT\|REPLACE" $(git diff --name-only --cached) | wc -l
# Debe ser: 0

# 3. Buscar mocks
grep -r "mock\|fake\|dummy" $(git diff --name-only --cached) | wc -l
# Debe ser: 0 (o justificados en tests)

# 4. Verificar que compila
make build  # o el comando correspondiente

# 5. Ejecutar tests
make test  # o el comando correspondiente
```

**SI ALGUNO FALLA → NO HACER COMMIT.**

---

## 🏆 ESTÁNDAR DE EXCELENCIA

```
NEXUS Corp = Excelencia Técnica

Excelencia = Completitud + Calidad + Testing + Documentación

Mediocridad = TODOs + Placeholders + Mocks + "Lo termino después"
```

**NEXUS Corp NO acepta mediocridad.**

---

## 🚀 FILOSOFÍA NEXUS

```
"Hecho bien o no hecho."
"Zero deuda técnica, siempre."
"El código es el producto, no el plan."
"Testing es parte de la implementación, no opcional."
"Si no funciona en el backend real, no funciona."
```

---

## 📞 ESCALACIÓN

Si una tarea no puede completarse 100% debido a:
- Bloqueador externo (servicio caído)
- Falta de información crítica
- Dependencia de hardware no disponible

**ENTONCES**:
1. Documentar el bloqueador claramente
2. Notificar al usuario
3. **NO** marcar como completada
4. **NO** dejar TODOs
5. Mover al backlog con estado "BLOCKED"

---

**Firmado: NEXUS Corp Engineering Standards**
**Versión: 1.0**
**Fecha: 2025-10-19**
**Vigencia: PERMANENTE**

---

🔷 **NEXUS Corp** - *Excelencia sin Compromisos*
