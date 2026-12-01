class EngineError(Exception):
    """Fehler der Engine: `code` (englisch, maschinenlesbar), `message` (deutsch)."""

    def __init__(self, code: str, message: str):
        super().__init__(message)
        self.code = code
        self.message = message
