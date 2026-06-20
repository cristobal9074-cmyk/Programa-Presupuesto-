# Release Process

## Prerrequisitos

- .NET 8 SDK
- Git
- Inno Setup 6 (solo para instalador `.exe`)
- Acceso al repositorio con permisos de push y creación de tags

## Pasos

### 1. Asegurar repositorio limpio

```powershell
git status --porcelain
# Debe devolver vacío
```

### 2. Validar versión en Directory.Build.props

```powershell
# La versión se lee de <VersionPrefix> en Directory.Build.props
# Es la ÚNICA fuente de verdad para la versión del producto
```

### 3. Ejecutar validación completa

```powershell
.\scripts\Validate-Release.ps1
# Ejecuta: restore → build → test
# Verifica: repo limpio, versión consistente
```

### 4. Bump versión (si aplica)

Editar `Directory.Build.props`:

```xml
<VersionPrefix>3.140.2</VersionPrefix>
```

### 5. Actualizar CLAUDE.md

Reflejar la nueva versión en la tabla de versiones del CLAUDE.md.

### 6. Actualizar CHANGELOG.md

Agregar entrada con los cambios de la nueva versión.

### 7. Commit de versionado

```powershell
git add Directory.Build.props CHANGELOG.md CLAUDE.md
git commit -m "release: bump to 3.140.2"
```

### 8. Tag semántico

```powershell
git tag v3.140.2
```

### 9. Push + tags

```powershell
git push origin master --tags
```

### 10. CI publica automáticamente

El workflow `.github/workflows/build.yml` detecta el tag `v*` y:
1. Build + test
2. Publica self-contained win-x64
3. Compila instalador Inno Setup
4. Genera ZIP fuente
5. SHA-256 de cada artefacto
6. Crea GitHub Release con artefactos

### 11. Verificar release en GitHub

Revisar que los artefactos estén completos en la página de releases.

### 12. Smoke test

Seguir `docs/SMOKE_TEST.md` para validar la instalación manualmente.

### 13. Publicar release notes

Editar las release notes en GitHub con cambios destacados.

### 14. Comunicar

Notificar a usuarios sobre la nueva versión disponible.

### 15. Post-release

Verificar que `git status --porcelain` sigue vacío y que no hay regresiones.
