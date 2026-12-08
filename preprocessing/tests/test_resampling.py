import pydicom
import SimpleITK as sitk
from pydicom.uid import generate_uid

from artemis_preprocessing.imaging.resampling import resample_ct


def test_resample_ct_reports_file_counts_and_series_descriptions(tmp_path, capsys):
    input_folder = tmp_path / "imaging"
    input_folder.mkdir()
    study_uid = generate_uid()
    series_uid = generate_uid()
    writer = sitk.ImageFileWriter()
    writer.KeepOriginalImageUIDOn()

    for index in range(2):
        image = sitk.Image([4, 4], sitk.sitkInt16)
        image.SetSpacing((1.5, 1.5))
        image.SetMetaData("0008|0060", "CT")
        image.SetMetaData("0008|103e", "Synthetic sCT")
        image.SetMetaData("0018|0050", "3")
        image.SetMetaData("0020|000d", study_uid)
        image.SetMetaData("0020|000e", series_uid)
        image.SetMetaData("0020|0032", f"0\\0\\{3 * index}")
        image.SetMetaData("0020|0037", "1\\0\\0\\0\\1\\0")
        writer.SetFileName(str(input_folder / f"CT_{index}.dcm"))
        writer.Execute(image)

    assert resample_ct(str(input_folder)) == "success"

    output_files = list(input_folder.glob("CT_Resampled_Slice_*.dcm"))
    assert len(output_files) == 4
    for path in output_files:
        header = pydicom.dcmread(path, stop_before_pixels=True)
        assert header.Modality == "CT"
        assert header.SeriesDescription == "Synthetic sCT Resampled"
    console = capsys.readouterr().out
    assert "sCT before resampling: 2 DICOM files | Series description: 'Synthetic sCT'\n" in console
    assert (
        "sCT after resampling: 4 DICOM files written | Series description: 'Synthetic sCT Resampled'\n"
        in console
    )
