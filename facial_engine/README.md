# Motor facial local

Instalar Python 3.12 x64 y marcar la opción **Add Python to PATH**.

Desde la carpeta `server`, instala los paquetes en la subcarpeta `facial_engine/runtime`:

```powershell
python -m pip install --target facial_engine/runtime -r facial_engine/requirements.txt
```

El backend añade `facial_engine/runtime` a `PYTHONPATH` y establece esa misma carpeta como raíz de modelos. En el primer uso, InsightFace descarga `buffalo_l` en `facial_engine/runtime/models`. La primera ejecución necesita internet; las siguientes funcionan sin conexión.

- `facial_engine/face_engine.py`: script del motor que recibe una imagen y devuelve el embedding.
- `facial_engine/requirements.txt`: versiones de las dependencias.
- `facial_engine/runtime/`: paquetes Python y modelos instalados; es necesario en ejecución y no debe borrarse mientras se use reconocimiento facial.
