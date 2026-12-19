import hashlib
import subprocess
import zipfile
from pathlib import Path

from test_app import ROOT

SETUP = ROOT / "dist" / "Notewll-Setup-0.14.0.exe"


def test_setup_reports_installed_size_in_rounded_up_kilobytes(tmp_path):
    (tmp_path / "app.exe").write_bytes(b"x" * 1024)
    model = tmp_path / "model"
    model.mkdir()
    (model / "weights").write_bytes(b"x" * 1025)
    result = subprocess.run([str(SETUP), "--installed-size", str(tmp_path)], capture_output=True, text=True, timeout=15)
    assert result.returncode == 0
    assert result.stdout == "3"


def test_setup_contains_the_exact_current_application():
    result = subprocess.run([str(SETUP), "--inspect"], capture_output=True, text=True, timeout=15)
    assert result.returncode == 0
    assert "engine=Vosk-small-English|model-download=none|offline-install=true" in result.stdout
    assert result.stdout.endswith(hashlib.sha256((ROOT / "build" / "Notewll.exe").read_bytes()).hexdigest())


def test_setup_contains_the_current_voice_matcher_and_optional_setup():
    result = subprocess.run([str(SETUP), '--inspect-handsfree'], capture_output=True, text=True, timeout=15)
    assert result.returncode == 0, result.stderr
    values = dict(field.split('=', 1) for field in result.stdout.split('|'))
    assert values['worker-sha256'] == hashlib.sha256((ROOT / 'engine/voice_match_worker.py').read_bytes()).hexdigest()
    assert values['setup-sha256'] == hashlib.sha256((ROOT / 'scripts/setup_handsfree.ps1').read_bytes()).hexdigest()


def test_setup_contains_the_current_accurate_worker_and_verified_detector():
    result = subprocess.run([str(SETUP), '--inspect-accuracy'], capture_output=True, text=True, timeout=15)
    assert result.returncode == 0, result.stderr
    values = dict(field.split('=', 1) for field in result.stdout.split('|'))
    assert values['worker-sha256'] == hashlib.sha256((ROOT / 'engine/accurate_worker.py').read_bytes()).hexdigest()
    assert values['detector-sha256'] == hashlib.sha256((ROOT / 'assets/silero_vad.onnx').read_bytes()).hexdigest()


def test_installed_optional_speech_setup_matches_source():
    result = subprocess.run([str(SETUP), '--inspect-optional-speech'], capture_output=True, text=True, timeout=15)
    assert result.returncode == 0, result.stderr
    assert result.stdout == hashlib.sha256((ROOT / 'scripts/setup_optional_speech.ps1').read_bytes()).hexdigest()
    assert (ROOT / 'build/engine/setup_optional_speech.ps1').read_bytes() == (ROOT / 'scripts/setup_optional_speech.ps1').read_bytes()


def test_setup_extracts_only_native_libraries(tmp_path):
    archive = tmp_path / "runtime.zip"
    with zipfile.ZipFile(archive, "w") as zip:
        zip.writestr("vosk-win64/libvosk.dll", b"native test fixture")
        zip.writestr("vosk-win64/unused.lib", b"not installed")
    target = tmp_path / "native"
    result = subprocess.run([str(SETUP), "--test-extract", str(archive), str(target), "dll"], capture_output=True, text=True)
    assert result.returncode == 0
    assert [p.name for p in target.iterdir()] == ["libvosk.dll"]


def test_setup_rejects_archive_path_traversal(tmp_path):
    archive = tmp_path / "model.zip"
    with zipfile.ZipFile(archive, "w") as zip:
        zip.writestr("model/../../outside.txt", b"should never be written")
    result = subprocess.run([str(SETUP), "--test-extract", str(archive), str(tmp_path / "model"), "model"], capture_output=True, text=True)
    assert result.returncode == 2 and "invalid path" in result.stderr
    assert not (tmp_path.parent / "outside.txt").exists()


def test_single_file_bundle_loads_its_own_offline_speech_engine(tmp_path):
    result = subprocess.run([str(SETUP), "--test-bundle", str(tmp_path)], capture_output=True, text=True, timeout=90)
    assert result.returncode == 0, result.stderr
    assert result.stdout == "bundle-ok|offline=true"
    assert (tmp_path / "native/libvosk.dll").is_file()
    assert (tmp_path / "model-small-en-us/am/final.mdl").is_file()
    assert (tmp_path / "Uninstall.exe").stat().st_size < 200_000
    # Existing pinned shortcuts must launch the same renamed payload.
    assert (tmp_path / "Notewll.exe").read_bytes() == (tmp_path / "LocalDictation.exe").read_bytes()
    result = subprocess.run([str(tmp_path / "Notewll.exe"), "--installed-speech-check"], capture_output=True, text=True, timeout=90)
    assert result.returncode == 0, result.stderr + result.stdout
    assert result.stdout == "speech-ready|offline=true"
    result = subprocess.run([str(tmp_path / "Notewll.exe"), "--edit-smoke"], capture_output=True, text=True, timeout=20)
    assert result.returncode == 0 and "NOTEWLL_EDIT_PASS" in result.stdout, result.stderr + result.stdout
    assert hashlib.sha256((ROOT / "dist/Notewll-Setup.exe").read_bytes()).digest() == hashlib.sha256(SETUP.read_bytes()).digest()
