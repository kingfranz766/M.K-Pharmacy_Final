using Microsoft.AspNetCore.Mvc;
using MK.Pharmacy.Services;
using MK.Pharmacy.Models; // Ensure we use the model namespace
using System.Threading.Tasks;
using System.Collections.Generic;

namespace MK.Pharmacy.Controllers
{
    public class BackupController : Controller
    {
        private readonly IBackupService _backupService;

        public BackupController(IBackupService backupService)
        {
            _backupService = backupService;
        }

        public IActionResult Index()
        {
            var allBackups = _backupService.GetAllBackups();

            ViewBag.SqlBackupPath = _backupService.GetSqlServerBackupPath();
            ViewBag.LocalBackupPath = _backupService.GetLocalBackupPath();

            return View(allBackups);
        }

        [HttpPost]
        public async Task<IActionResult> CreateBackup()
        {
            var result = await _backupService.CreateBackupAsync();

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> RestoreBackup(string fileName)
        {
            var result = await _backupService.RestoreBackupAsync(fileName);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult DeleteBackup(string fileName)
        {
            var result = _backupService.DeleteBackup(fileName);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult DownloadBackup(string fileName)
        {
            var result = _backupService.GetBackupFile(fileName);

            if (result.Content != null)
            {
                return File(result.Content, "application/octet-stream", result.FileName);
            }

            TempData["ErrorMessage"] = "Could not download backup. File not found locally.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UploadBackup(IFormFile backupFile)
        {
            var result = await _backupService.UploadBackupAsync(backupFile);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction("Index");
        }
    }
}