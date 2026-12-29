// Executed inside readPageState, with exactly the same identity and blocker checks.
if (options?.petFrameId || options?.petPlayId) {
  if (loginRequired || verificationRequired || privateChatVisible || liveRoom || livePreview || imagePost ||
      !element?.isConnected || !video || video.id !== (options.petFrameId || options.petPlayId) || videoIdentityConflict ||
      videoElements.length > 1 && !primaryPlayer || video.readyState < 2 || element.seeking ||
      video.width < 2 || video.height < 2 || element.closest('[inert],[aria-hidden="true"]')) return { unavailable: true };
  const {x,y,width,height} = video.viewport;
  const stack = document.elementsFromPoint(x + width/2, y + height/2);
  const overlay = stack[0]?.closest('[role="dialog"],[aria-modal=true]');
  if ((overlay && !overlay.contains(element)) ||
      stack.some(el=>el.closest('[data-e2e="im-dialog"],[data-e2e="conversation-item"],#captcha_container'))) return { unavailable: true };
  if (options.petPlayId) {
    if (element.paused && !element.ended) void element.play().catch(()=>{});
    return {requested:true};
  }
  const canvas = document.createElement('canvas');
  const scale = Math.min(1,1024/Math.max(video.width,video.height));
  canvas.width = Math.max(2,Math.round(video.width*scale));
  canvas.height = Math.max(2,Math.round(video.height*scale));
  try {
    const context = canvas.getContext('2d',{alpha:false});
    if (!context) return { fallback: true };
    context.drawImage(element,0,0,canvas.width,canvas.height);
    const data=canvas.toDataURL('image/jpeg',.72);
    if (data.startsWith('data:image/jpeg;base64,/9j/') && data.length < 3200000)
      return { jpeg:data.slice(data.indexOf(',')+1), at:element.currentTime };
  } catch { /* Video source doesn't support canvas. Try the same clipped viewport. */ }
  finally { canvas.width = canvas.height = 0; }
  return { fallback:true };
}
