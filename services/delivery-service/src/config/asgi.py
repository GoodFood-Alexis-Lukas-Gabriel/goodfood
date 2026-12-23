"""Point d'entrée du serveur ASGI. Le flux de suivi demande un serveur ASGI : décision D-04 du livret Scrum."""

import os

from django.core.asgi import get_asgi_application

os.environ.setdefault("DJANGO_SETTINGS_MODULE", "config.settings")
application = get_asgi_application()
