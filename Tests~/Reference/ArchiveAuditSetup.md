# Running the archive-dependent reference audits

The archive-only helpers require standard-library Python plus either Linux OpenSSL
(with the legacy Blowfish functions available) or PyCryptodome. NumPy and Pillow
are only imported by the diagnostic model and texture exporter, not by archive
unpacking. For Windows, use a local virtual environment rather than a system
Python install (run from the package root):

```powershell
python -m venv .venv-reference
.\.venv-reference\Scripts\python.exe -m pip install pycryptodome
.\.venv-reference\Scripts\python.exe -B Tests~/Reference/check_vertex_storage_views.py PATH_TO_PROBES PATH_TO_ENV_ZIP PATH_TO_MFX
.\.venv-reference\Scripts\python.exe -B Tests~/Reference/check_material_shader_closure.py PATH_TO_PROBES PATH_TO_ENV_ZIP PATH_TO_MFX
```

The probe directory, environment ZIP and MFX are private original validation
inputs; do not commit them. Keep the local virtual environment untracked.
On Linux/WSL, where OpenSSL exports the needed Blowfish functions, use the
same scripts with `python3 -BS` to verify that no site packages are needed.
Only the Linux OpenSSL path was executed in DD131; the Windows path still
needs validation. If OpenSSL is unavailable, install PyCryptodome in an
isolated environment instead. Other reference scripts may have additional
requirements.
