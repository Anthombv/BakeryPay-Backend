import base64, json, os, sys
from contextlib import redirect_stdout
sys.path.insert(0, os.path.dirname(__file__))
import cv2
import numpy as np
from insightface.app import FaceAnalysis

model_root = os.environ.get("BAKERYPAY_FACE_MODEL_ROOT", os.path.dirname(__file__))

with redirect_stdout(sys.stderr):
    app = FaceAnalysis(name="buffalo_l", root=model_root, providers=["CPUExecutionProvider"])
    app.prepare(ctx_id=0, det_size=(640, 640))

def analyze_face(value):
    image = cv2.imdecode(np.frombuffer(base64.b64decode(value), np.uint8), cv2.IMREAD_COLOR)
    faces = app.get(image) if image is not None else []
    if len(faces) != 1:
        raise ValueError("Se requiere exactamente un rostro.")
    face = faces[0]
    eye_distance = np.linalg.norm(face.kps[0] - face.kps[1])
    return {
        "embedding": face.embedding.tolist(),
        "estimatedHeadWidth": float(2 * eye_distance),
    }

try:
    request = json.load(sys.stdin)
    print(json.dumps(analyze_face(request["imageBase64"])))
except Exception as error:
    print(json.dumps({"error": str(error)}))
    sys.exit(1)
